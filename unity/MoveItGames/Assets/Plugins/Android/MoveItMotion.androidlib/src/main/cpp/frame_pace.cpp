// When the games' frames were ready, collected by Android's compositor and shown (2026-12-22), for FramePacer.cs, which
// starts each frame so that it is ready just before it's collected: a game that kept a steady 60 always had one finished
// frame more waiting in front of the screen, 17 ms of delay for nothing. The times are Android's own
// (EGL_ANDROID_get_frame_timestamps, CLOCK_MONOTONIC ns), asked for on Unity's render thread (GL.IssuePluginEvent at a frame's
// start: after the present of the frame before, before its own). Also the precise sleep the pacer needs.
#include <EGL/egl.h>
#include <EGL/eglext.h>

#include <atomic>
#include <cerrno>
#include <cstdint>
#include <cstring>
#include <ctime>
#include <mutex>

namespace {

constexpr int kSlots = 16;            // frames on their way
constexpr int kResults = 32;
constexpr int kPatience = 12;         // frames after which one without its times is given up

struct OnTheWay {
    EGLuint64KHR id = 0;
    int64_t begun = 0;
    int number = -1;                  // the frame's own count, -1 = free
};
struct Shown {
    int64_t begun, ready, latched, presented;
};

std::atomic<int64_t> g_begun[kSlots];   // by frame number, written by the main thread before the event
std::atomic<int> g_state{-1};           // -1 not looked yet, 0 the driver has no frame times, 1 it has

// render thread only
OnTheWay g_way[kSlots];
EGLSurface g_surface = EGL_NO_SURFACE;
PFNEGLGETNEXTFRAMEIDANDROIDPROC g_nextId = nullptr;
PFNEGLGETFRAMETIMESTAMPSANDROIDPROC g_times = nullptr;
PFNEGLGETFRAMETIMESTAMPSUPPORTEDANDROIDPROC g_supported = nullptr;

std::mutex g_lock;
Shown g_results[kResults];
int g_count = 0;                        // results waiting for the main thread

bool Look(EGLDisplay display, EGLSurface surface) {
    if (g_nextId == nullptr) {
        const char* extensions = eglQueryString(display, EGL_EXTENSIONS);
        if (extensions == nullptr || std::strstr(extensions, "EGL_ANDROID_get_frame_timestamps") == nullptr) return false;
        g_nextId = (PFNEGLGETNEXTFRAMEIDANDROIDPROC)eglGetProcAddress("eglGetNextFrameIdANDROID");
        g_times = (PFNEGLGETFRAMETIMESTAMPSANDROIDPROC)eglGetProcAddress("eglGetFrameTimestampsANDROID");
        g_supported = (PFNEGLGETFRAMETIMESTAMPSUPPORTEDANDROIDPROC)eglGetProcAddress("eglGetFrameTimestampSupportedANDROID");
        if (g_nextId == nullptr || g_times == nullptr || g_supported == nullptr) return false;
    }
    return g_supported(display, surface, EGL_RENDERING_COMPLETE_TIME_ANDROID) &&
           g_supported(display, surface, EGL_COMPOSITION_LATCH_TIME_ANDROID) &&
           g_supported(display, surface, EGL_DISPLAY_PRESENT_TIME_ANDROID) &&
           eglSurfaceAttrib(display, surface, EGL_TIMESTAMPS_ANDROID, EGL_TRUE);
}

// number: the frame that begins, as counted by the main thread
void OnFrameBegins(int number) {
    EGLDisplay display = eglGetCurrentDisplay();
    EGLSurface surface = eglGetCurrentSurface(EGL_DRAW);
    if (display == EGL_NO_DISPLAY || surface == EGL_NO_SURFACE || g_state.load() == 0) return;
    if (surface != g_surface) {          // the first one, or a new one (the app came back)
        for (OnTheWay& w : g_way) w.number = -1;
        g_surface = surface;
        const bool can = Look(display, surface);
        if (!can && g_state.load() < 0) g_state.store(0);
        if (!can) return;
        g_state.store(1);
    }
    EGLuint64KHR id = 0;
    if (g_nextId(display, surface, &id)) {
        OnTheWay& w = g_way[number % kSlots];
        w.id = id;
        w.begun = g_begun[number % kSlots].load();
        w.number = number;
    }
    // the ones that must be on the screen by now
    static const EGLint names[3] = {EGL_RENDERING_COMPLETE_TIME_ANDROID, EGL_COMPOSITION_LATCH_TIME_ANDROID,
                                    EGL_DISPLAY_PRESENT_TIME_ANDROID};
    for (OnTheWay& w : g_way) {
        if (w.number < 0 || number - w.number < 4) continue;
        EGLnsecsANDROID t[3] = {0, 0, 0};
        const bool known = g_times(display, surface, w.id, 3, names, t);
        if (known && t[0] > 0 && t[1] > 0 && t[2] > 0) {
            std::lock_guard<std::mutex> hold(g_lock);
            if (g_count == kResults) {
                std::memmove(g_results, g_results + 1, sizeof(Shown) * (kResults - 1));
                g_count--;
            }
            g_results[g_count++] = {w.begun, (int64_t)t[0], (int64_t)t[1], (int64_t)t[2]};
            w.number = -1;
        } else if (!known || number - w.number > kPatience) {
            w.number = -1;
        }
    }
}

int64_t Now() {
    timespec t;
    clock_gettime(CLOCK_MONOTONIC, &t);
    return t.tv_sec * 1000000000LL + t.tv_nsec;
}

}  // namespace

extern "C" {

#define TUNDU_EXPORT __attribute__((visibility("default")))

/// The render event's callback; its id is the frame's number.
TUNDU_EXPORT void* tundu_pace_func() { return (void*)&OnFrameBegins; }

/// -1 no frame yet, 0 this device doesn't say when frames are shown, 1 it does.
TUNDU_EXPORT int32_t tundu_pace_state() { return g_state.load(); }

TUNDU_EXPORT int64_t tundu_pace_now() { return Now(); }

/// Main thread, before the frame's render event.
TUNDU_EXPORT void tundu_pace_begin(int32_t number, int64_t at) { g_begun[number % kSlots].store(at); }

/// The frames shown since the last call, oldest first: begun, ready, collected, shown (ns each). Returns how many.
TUNDU_EXPORT int32_t tundu_pace_shown(int64_t* out, int32_t most) {
    std::lock_guard<std::mutex> hold(g_lock);
    const int n = g_count < most ? g_count : most;
    std::memcpy(out, g_results + (g_count - n), sizeof(Shown) * n);
    g_count = 0;
    return n;
}

TUNDU_EXPORT void tundu_pace_sleep(int64_t until) {
    timespec t{(time_t)(until / 1000000000LL), (long)(until % 1000000000LL)};
    while (clock_nanosleep(CLOCK_MONOTONIC, TIMER_ABSTIME, &t, nullptr) == EINTR) {
    }
}

}  // extern "C"
