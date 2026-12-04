// The NPU pose engine from the box's shell, without the app (built by tools/npu/build_native.py):
//   pose_npu_test <detector.rknn> <landmarks.rknn> <label> <out_dir> <name.WxH.rgba>... [--loops N] [--frames F]
//                 [--crop]
// Each picture (raw RGBA, its size in the name) as F frames in a row (1: the detector, 2: then the crop from the
// landmarks, smoothed): the last one into <out_dir>/<name>.<label>.json for tools/npu/compare.py --box. Then timings
// on the first picture: the detector + landmarks every frame, and tracking (landmarks only), N frames each.
// --crop: each picture is a landmark model crop (compare.py --write-crops): the landmark model alone on it as it is,
// landmarks in the crop's pixels, for compare.py --crops (no timings).
//   pose_npu_test <detector.rknn> <landmarks.rknn> <label> <out_dir> --clip <clip.mjpg> [--order serial|pipelined|threads]
// A raw camera clip (tools/motion/box_clip.py; capture times from the <clip>.log beside it) frame by frame, every pose
// into <out_dir>/<clip>.<label>.jsonl in the recorder's format (tools/motion/model_errors.py, shake_report.py).
// serial: MediaPipe's own order (each crop from the frame before); pipelined: each crop made before the frame before
// has run (always one frame older: what the app does when the NPU isn't done in time, the worst case); threads: the
// app's two threads for real, as fast as the frames decode (checks the engine's locking; crops as they come).
// --idle: like the app's service with nobody in view for 2 s: the detector then looks only every 8th frame (the three
// frames before a look go into its running average, PoseNpu::Watch), instead of on every frame.
// With --people 2 [--rate R]: the clip in the app's two-player mode (up to two followed, R landmark runs a second shared
// between them), frame by frame in MediaPipe's order: how one person fares in it (frames with their pose, tracks started,
// tracks ended, the detector's runs) and a line per frame in <out_dir>/<clip>.<label>.people.txt: the frame, d = the
// detector ran, each landmark run's track with f (a pose), c (a dip: kept, no pose) or x (the track ended) and its pose
// score, then how many are followed after the frame.
// The summary counts the ghosts too (new tracks the upright check ended), the dips (frames whose pose score was low
// while the person stayed followed) and the frames whose sides were put back. The jsonl has a line per person found,
// "id" = its track (tools/npu/two_score.py splits them). --focus-left S: whoever is on the picture's left half has the
// focus (PoseNpu::SetFocus, that share of the runs). To compare on the same clip, in the
// environment: TUNDU_NPU_BOOST=0 (MediaPipe's plain detector input) or =clahe (the local contrast of 2026-11-09),
// TUNDU_NPU_UPRIGHT=0, TUNDU_NPU_TRUST=0 (the heatmap's trust, the hold, the quick visibility; its parts alone:
// TUNDU_NPU_HOLD=0, TUNDU_NPU_CAP=0, TUNDU_NPU_RESCUE=0), TUNDU_NPU_SWAP=0 (the left/right guard), TUNDU_NPU_COAST=0 (a
// low pose score ends the track at once), TUNDU_NPU_BACKOFF=0. All of them = the engine of 2026-11-08.
//   pose_npu_test --bench <model.rknn>... [--loops N]
// Any RKNN model's time on the NPU with a uint8 input of its size (a grey picture): the run alone (RKNN's own count) and
// with setting the input and getting the outputs as floats, the median of N runs (2026-11-21: MediaPipe's hand landmark
// models, for a close-up precise way in Pikturo!).
// --yuv / --yuvrgba (with --clip, any order or --people): each decoded frame turned into NV12, the camera's YUV, then
// --yuv: the engine reads that YUV (the app since 2026-12-03); --yuvrgba: the same YUV converted the way CameraX did, then
// the RGBA path (the app before). The two must write the same poses (tools: compare the jsonl files without the timings).
//   pose_npu_test --selftest
// No models: the picture work the camera thread does on every frame (the game's camera picture: frame_scale.h; the
// detector's shrink: DetectorEye; the landmark crop and the YUV conversion, yuv_rgb.h), its ARM code against the plain C
// it must equal byte for byte, the YUV paths against the RGBA paths on the same frames converted as CameraX did, and each
// one's time.
#include <android/bitmap.h>
#include <android/imagedecoder.h>
#include <time.h>

#include <algorithm>
#include <chrono>
#include <cmath>
#include <condition_variable>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <deque>
#include <functional>
#include <mutex>
#include <string>
#include <thread>
#include <vector>

#include "frame_scale.h"
#include "pose_npu.h"
#include "rknn_api.h"

using tundu::Pose;
using tundu::PoseNpu;

static std::vector<uint8_t> ReadFile(const std::string& path) {
    std::vector<uint8_t> data;
    FILE* f = std::fopen(path.c_str(), "rb");
    if (!f) return data;
    std::fseek(f, 0, SEEK_END);
    data.resize((size_t)std::ftell(f));
    std::fseek(f, 0, SEEK_SET);
    if (std::fread(data.data(), 1, data.size(), f) != data.size()) data.clear();
    std::fclose(f);
    return data;
}

struct Picture {
    std::string name;
    int width = 0, height = 0;
    std::vector<uint8_t> pixels;
};

static bool LoadPicture(const std::string& path, Picture* p) {
    std::string base = path.substr(path.find_last_of('/') + 1);
    size_t ext = base.rfind(".rgba"), dot = base.rfind('.', ext - 1);
    if (ext == std::string::npos || dot == std::string::npos) return false;
    if (std::sscanf(base.c_str() + dot + 1, "%dx%d", &p->width, &p->height) != 2) return false;
    p->name = base.substr(0, dot);
    p->pixels = ReadFile(path);
    return p->pixels.size() == (size_t)p->width * p->height * 4;
}

static void WriteJson(const std::string& path, const Pose& pose, const Picture& pic) {
    FILE* f = std::fopen(path.c_str(), "w");
    if (!f) return;
    std::fprintf(f, "{\"found\": %s, \"score\": %.5f, \"detectMs\": %.2f, \"landmarkMs\": %.2f,\n \"xy\": [",
                 pose.found ? "true" : "false", pose.score, pose.detectMs, pose.landmarkMs);
    for (int i = 0; i < tundu::kPoseLandmarks; i++)
        std::fprintf(f, "%s[%.3f, %.3f]", i ? ", " : "", pose.lm[i][0] * pic.width, pose.lm[i][1] * pic.height);
    std::fprintf(f, "],\n \"world\": [");
    for (int i = 0; i < tundu::kPoseLandmarks; i++)
        std::fprintf(f, "%s[%.5f, %.5f, %.5f]", i ? ", " : "", pose.world[i][0], pose.world[i][1], pose.world[i][2]);
    std::fprintf(f, "],\n \"visibility\": [");
    for (int i = 0; i < tundu::kPoseLandmarks; i++) std::fprintf(f, "%s%.4f", i ? ", " : "", pose.lm[i][3]);
    std::fprintf(f, "],\n \"roi\": [%.2f, %.2f, %.2f, %.4f]}\n", pose.roi[0], pose.roi[1], pose.roi[2], pose.roi[3]);
    std::fclose(f);
}

struct Stat {
    double sum = 0, min = 1e9, max = 0;
    int n = 0;
    void Add(double v) {
        sum += v;
        n++;
        if (v < min) min = v;
        if (v > max) max = v;
    }
    void Print(const char* what) const {
        if (n) std::printf("  %-26s %6.2f ms mean, %6.2f min, %6.2f max (%d frames)\n", what, sum / n, min, max, n);
    }
};

// ---------------------------------------------------------------- clips
static double Ms() {
    return std::chrono::duration<double, std::milli>(std::chrono::steady_clock::now().time_since_epoch()).count();
}

// The JPEG frames of an MJPEG stream: (offset, length) from each start-of-image to the next.
static std::vector<std::pair<size_t, size_t>> SplitJpegs(const std::vector<uint8_t>& data) {
    std::vector<size_t> starts;
    for (size_t i = 0; i + 2 < data.size(); i++)
        if (data[i] == 0xFF && data[i + 1] == 0xD8 && data[i + 2] == 0xFF) starts.push_back(i);
    std::vector<std::pair<size_t, size_t>> frames;
    for (size_t k = 0; k < starts.size(); k++)
        frames.push_back({starts[k], (k + 1 < starts.size() ? starts[k + 1] : data.size()) - starts[k]});
    return frames;
}

// v4l2-ctl --verbose: "ts: 1922.690083" per frame (seconds).
static std::vector<double> CaptureTimes(const std::string& logPath) {
    std::vector<double> times;
    FILE* f = std::fopen(logPath.c_str(), "r");
    if (!f) return times;
    char line[512];
    while (std::fgets(line, sizeof(line), f)) {
        const char* p = std::strstr(line, "ts: ");
        if (p) times.push_back(std::atof(p + 4));
    }
    std::fclose(f);
    return times;
}

struct Frame {
    std::vector<uint8_t> pixels;
    int width = 0, height = 0, stride = 0;
};

// ---------------------------------------------------------------- YUV frames
// A YUV_420_888 frame in memory: planes laid out like NV12 (layout 0), NV21 (1), I420 (2), or U and V in planes of their
// own with pixel stride 2 (3: Android allows it; only the plain C reads it), rows padded.
struct YuvFrame {
    std::vector<uint8_t> luma, chroma;
    tundu::Yuv yuv;
};

static void LayOut(int W, int H, int layout, YuvFrame* f) {
    const int pad = 32, cw = (W + 1) / 2, ch = (H + 1) / 2;
    tundu::Yuv& y = f->yuv;
    y.width = W;
    y.height = H;
    y.yStride = W + pad;
    f->luma.resize((size_t)y.yStride * H);
    y.y = f->luma.data();
    if (layout <= 1) {                   // one plane of pairs
        y.uvPixelStride = 2;
        y.uvStride = cw * 2 + pad;
        f->chroma.resize((size_t)y.uvStride * ch);
        y.u = f->chroma.data() + (layout == 0 ? 0 : 1);
        y.v = f->chroma.data() + (layout == 0 ? 1 : 0);
    } else if (layout == 2) {            // two planes
        y.uvPixelStride = 1;
        y.uvStride = cw + pad;
        f->chroma.resize((size_t)y.uvStride * ch * 2);
        y.u = f->chroma.data();
        y.v = f->chroma.data() + (size_t)y.uvStride * ch;
    } else {                             // two planes, every other byte
        y.uvPixelStride = 2;
        y.uvStride = cw * 2 + pad;
        f->chroma.resize((size_t)y.uvStride * ch * 2);
        y.u = f->chroma.data();
        y.v = f->chroma.data() + (size_t)y.uvStride * ch;
    }
}

// The whole frame converted pixel by pixel with the definition (yuv_rgb.h YuvPixel): CameraX's RGBA frame.
static void ToRgba(const tundu::Yuv& f, uint8_t* rgba, int stride) {
    for (int y = 0; y < f.height; y++)
        for (int x = 0; x < f.width; x++) {
            uint8_t* p = rgba + (size_t)y * stride + (size_t)x * 4;
            const size_t c = (size_t)(y >> 1) * f.uvStride + (size_t)(x >> 1) * f.uvPixelStride;
            tundu::YuvPixel(f.y[(size_t)y * f.yStride + x], f.u[c], f.v[c], p);
            p[3] = 255;
        }
}

// A decoded clip frame as NV12, the way a camera would carry it (full-range BT.601, each block's chroma from its 2 x 2
// pixels): only so that recorded clips can go through the YUV path; any formula would do.
static void ToNv12(const Frame& in, YuvFrame* out) {
    LayOut(in.width, in.height, 0, out);
    tundu::Yuv& f = out->yuv;
    for (int y = 0; y < in.height; y++) {
        const uint8_t* p = in.pixels.data() + (size_t)y * in.stride;
        uint8_t* l = out->luma.data() + (size_t)y * f.yStride;
        for (int x = 0; x < in.width; x++, p += 4) l[x] = uint8_t((77 * p[0] + 150 * p[1] + 29 * p[2] + 128) >> 8);
    }
    for (int cy = 0; cy < (in.height + 1) / 2; cy++)
        for (int cx = 0; cx < (in.width + 1) / 2; cx++) {
            int r = 0, g = 0, b = 0, n = 0;
            for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++) {
                    const int x = 2 * cx + dx, y = 2 * cy + dy;
                    if (x >= in.width || y >= in.height) continue;
                    const uint8_t* p = in.pixels.data() + (size_t)y * in.stride + (size_t)x * 4;
                    r += p[0];
                    g += p[1];
                    b += p[2];
                    n++;
                }
            r /= n;
            g /= n;
            b /= n;
            uint8_t* c = out->chroma.data() + (size_t)cy * f.uvStride + (size_t)cx * 2;
            c[0] = tundu::Clamp255(((-43 * r - 85 * g + 128 * b + 128) >> 8) + 128);
            c[1] = tundu::Clamp255(((128 * r - 107 * g - 21 * b + 128) >> 8) + 128);
        }
}

// A clip frame for the engine: the decoded RGBA as it is (frames "rgba"), or as NV12 read as YUV ("yuv"), or that NV12
// converted the way CameraX did and read as RGBA ("yuvrgba").
struct ClipPicture {
    std::string kind = "rgba";
    YuvFrame nv12;
    double convertMs = 0;   // the last frame's NV12 (and back), part of no timing the engine reports
    bool IsYuv() const { return kind == "yuv"; }
    void From(Frame& fr) {
        if (kind == "rgba") return;
        const double t0 = std::chrono::duration<double, std::milli>(std::chrono::steady_clock::now().time_since_epoch()).count();
        ToNv12(fr, &nv12);
        if (kind == "yuvrgba") ToRgba(nv12.yuv, fr.pixels.data(), fr.stride);
        convertMs = std::chrono::duration<double, std::milli>(std::chrono::steady_clock::now().time_since_epoch()).count() - t0;
    }
    // the engine's calls on this frame (img: the decoded RGBA, or CameraX's conversion of the NV12)
    int Prepare(PoseNpu& npu, const tundu::Rgba& img, int64_t t) const {
        return IsYuv() ? npu.Prepare(nv12.yuv, t) : npu.Prepare(img, t);
    }
    bool Process(PoseNpu& npu, const tundu::Rgba& img, int64_t t, Pose* pose) const {
        return IsYuv() ? npu.Process(nv12.yuv, t, pose) : npu.Process(img, t, pose);
    }
    bool Process(PoseNpu& npu, const tundu::Rgba& img, int64_t t, tundu::Frame* frame) const {
        return IsYuv() ? npu.Process(nv12.yuv, t, frame) : npu.Process(img, t, frame);
    }
    void Watch(PoseNpu& npu, const tundu::Rgba& img, int64_t t) const {
        if (IsYuv()) npu.Watch(nv12.yuv, t);
        else npu.Watch(img, t);
    }
};

static bool Decode(const uint8_t* jpeg, size_t size, Frame* out) {
    AImageDecoder* dec = nullptr;
    if (AImageDecoder_createFromBuffer(jpeg, size, &dec) != ANDROID_IMAGE_DECODER_SUCCESS) return false;
    const AImageDecoderHeaderInfo* info = AImageDecoder_getHeaderInfo(dec);
    out->width = AImageDecoderHeaderInfo_getWidth(info);
    out->height = AImageDecoderHeaderInfo_getHeight(info);
    AImageDecoder_setAndroidBitmapFormat(dec, ANDROID_BITMAP_FORMAT_RGBA_8888);
    out->stride = (int)AImageDecoder_getMinimumStride(dec);
    out->pixels.resize((size_t)out->stride * out->height);
    const int ret = AImageDecoder_decodeImage(dec, out->pixels.data(), out->stride, out->pixels.size());
    AImageDecoder_delete(dec);
    return ret == ANDROID_IMAGE_DECODER_SUCCESS;
}

// One line of the recorder's format (tools/motion: 17 COCO joints x, y, z, visibility and world joints); id = the
// person's track (two people: --people 2 --clip writes a line per person found, each with its track).
static void WriteLine(FILE* f, const std::string& label, int n, double seconds, int width, int height,
                      const Pose& pose, int id = 0) {
    static const int kCoco[17] = {0, 2, 5, 7, 8, 11, 12, 13, 14, 15, 16, 23, 24, 25, 26, 27, 28};
    std::fprintf(f, "{\"v\":1,\"src\":\"box-npu-%s\",\"t\":%lld,\"f\":%d,\"w\":%d,\"h\":%d,\"inf\":%.2f,\"crop\":%.2f,"
                    "\"npu\":%.2f,\"det\":%d,\"dip\":%d,\"sw\":%d,\"people\":[",
                 label.c_str(), 1800000000000LL + (long long)std::llround(seconds * 1000), n, width, height,
                 pose.totalMs, pose.cropMs, pose.npuMs, pose.detected ? 1 : 0, pose.coasting ? 1 : 0,
                 pose.swapped ? 1 : 0);
    if (pose.found) {
        std::fprintf(f, "{\"id\":%d,\"score\":%.3f,\"k\":[", id, pose.score);
        for (int j = 0; j < 17; j++) {
            const float* l = pose.lm[kCoco[j]];
            std::fprintf(f, "%s%.5f,%.5f,%.5f,%.4f", j ? "," : "", l[0], l[1], l[2], l[3]);
        }
        std::fprintf(f, "],\"wk\":[");
        for (int j = 0; j < 17; j++) {
            const float* w = pose.world[kCoco[j]];
            std::fprintf(f, "%s%.5f,%.5f,%.5f", j ? "," : "", w[0], w[1], w[2]);
        }
        std::fprintf(f, "],\"trust\":[");   // the heatmap's backing of each joint's position (0..1)
        for (int j = 0; j < 17; j++) std::fprintf(f, "%s%.2f", j ? "," : "", pose.trust[kCoco[j]]);
        std::fprintf(f, "]}");
    }
    std::fprintf(f, "]}\n");
}

static int RunClip(PoseNpu& npu, const std::string& label, const std::string& outDir, const std::string& clipPath,
                   const std::string& order, bool idleLooks, const std::string& frames) {
    ClipPicture pic;
    pic.kind = frames;
    const std::vector<uint8_t> data = ReadFile(clipPath);
    const auto jpegs = SplitJpegs(data);
    std::string log = clipPath.substr(0, clipPath.rfind('.')) + ".log";
    std::vector<double> times = CaptureTimes(log);
    if (times.size() < jpegs.size()) {
        times.clear();
        for (size_t i = 0; i < jpegs.size(); i++) times.push_back(i / 30.0);
    }
    const std::string base = clipPath.substr(clipPath.find_last_of('/') + 1);
    const std::string outPath = outDir + "/" + base.substr(0, base.rfind('.')) + "." + label + ".jsonl";
    FILE* out = std::fopen(outPath.c_str(), "w");
    if (!out || jpegs.empty()) {
        std::fprintf(stderr, "can't read %s or write %s\n", clipPath.c_str(), outPath.c_str());
        return 2;
    }
    auto seconds = [&](size_t n) { return times[n] - times[0]; };
    auto ns = [&](size_t n) { return (int64_t)std::llround(seconds(n) * 1e9) + 1; };
    Stat decode, crop, run, frame, look, convert;
    int found = 0, detections = 0, ghosts = 0, dips = 0, swaps = 0;
    size_t lastSeen = 0;    // the last frame with someone followed (--idle)
    const double started = Ms();
    Frame fr;
    Pose pose;
    if (!Decode(data.data() + jpegs[0].first, jpegs[0].second, &fr)) {
        std::fprintf(stderr, "can't decode the first frame of %s\n", clipPath.c_str());
        return 2;
    }
    const int W = fr.width, H = fr.height;
    if (order == "threads") {
        // the app's shape: this thread decodes and crops, a worker runs the NPU; one job queued at most
        std::mutex m;
        std::condition_variable cv;
        std::deque<std::pair<int, size_t>> jobs;   // slot, frame
        bool busy = false, done = false;
        std::thread worker([&] {
            Pose p;
            for (;;) {
                std::pair<int, size_t> job;
                {
                    std::unique_lock<std::mutex> lock(m);
                    cv.wait(lock, [&] { return done || !jobs.empty(); });
                    if (jobs.empty()) return;
                    job = jobs.front();
                    jobs.pop_front();
                    busy = true;
                }
                npu.RunJob(job.first, &p);
                crop.Add(p.cropMs);
                run.Add(p.totalMs);
                WriteLine(out, label, (int)job.second, seconds(job.second), W, H, p);
                std::lock_guard<std::mutex> lock(m);
                found += p.found;
                ghosts += p.rejected;
                dips += p.coasting;
                swaps += p.swapped;
                busy = false;
                cv.notify_all();
            }
        });
        for (size_t n = 0; n < jpegs.size(); n++) {
            const double d0 = Ms();
            if (!Decode(data.data() + jpegs[n].first, jpegs[n].second, &fr)) continue;
            decode.Add(Ms() - d0);
            pic.From(fr);
            convert.Add(pic.convertMs);
            const tundu::Rgba img{fr.pixels.data(), fr.width, fr.height, fr.stride};
            const int slot = pic.Prepare(npu, img, ns(n));
            std::unique_lock<std::mutex> lock(m);
            cv.wait(lock, [&] { return !busy && jobs.empty(); });
            if (slot >= 0 && npu.Tracking()) {
                jobs.push_back({slot, n});
                cv.notify_all();
                continue;
            }
            lock.unlock();   // the worker is idle: no job queued or running until the next push
            pic.Process(npu, img, ns(n), &pose);   // nobody followed: the detector, here
            detections += pose.detected;
            found += pose.found;
            ghosts += pose.rejected;
            WriteLine(out, label, (int)n, seconds(n), W, H, pose);
        }
        {
            std::unique_lock<std::mutex> lock(m);
            cv.wait(lock, [&] { return !busy && jobs.empty(); });
            done = true;
            cv.notify_all();
        }
        worker.join();
    } else {
        int pending = -1;
        size_t pendingFrame = 0;
        for (size_t n = 0; n < jpegs.size(); n++) {
            const double d0 = Ms();
            if (!Decode(data.data() + jpegs[n].first, jpegs[n].second, &fr)) continue;
            decode.Add(Ms() - d0);
            pic.From(fr);
            convert.Add(pic.convertMs);
            const tundu::Rgba img{fr.pixels.data(), fr.width, fr.height, fr.stride};
            const double f0 = Ms();
            if (order == "pipelined") {
                // the crop before the frame before has run: its crop box is one frame older
                const int slot = pic.Prepare(npu, img, ns(n));
                if (pending >= 0) {
                    npu.RunJob(pending, &pose);
                    crop.Add(pose.cropMs);
                    run.Add(pose.totalMs);
                    found += pose.found;
                    ghosts += pose.rejected;
                    dips += pose.coasting;
                    swaps += pose.swapped;
                    WriteLine(out, label, (int)pendingFrame, seconds(pendingFrame), W, H, pose);
                    pending = -1;
                }
                if (slot >= 0 && npu.Tracking()) {
                    pending = slot;
                    pendingFrame = n;
                    frame.Add(Ms() - f0);
                    continue;
                }
            }
            if (idleLooks && !npu.Tracking() && n > lastSeen + 60 && n % 8 != 0) {
                // idle: three frames before each look are only watched, the others not even that
                if (n % 8 >= 5) pic.Watch(npu, img, ns(n));
                pose = Pose();
                WriteLine(out, label, (int)n, seconds(n), W, H, pose);
                continue;
            }
            pic.Process(npu, img, ns(n), &pose);
            detections += pose.detected;
            ghosts += pose.rejected;
            dips += pose.coasting;
            swaps += pose.swapped;
            if (pose.detected) look.Add(pose.detectMs);
            if (!pose.detected) {
                crop.Add(pose.cropMs);
                run.Add(pose.totalMs - pose.cropMs);
            }
            found += pose.found;
            if (npu.Tracking()) lastSeen = n;
            WriteLine(out, label, (int)n, seconds(n), W, H, pose);
            frame.Add(Ms() - f0);
        }
        if (pending >= 0) {
            npu.RunJob(pending, &pose);
            found += pose.found;
            ghosts += pose.rejected;
            WriteLine(out, label, (int)pendingFrame, seconds(pendingFrame), W, H, pose);
        }
    }
    std::fclose(out);
    std::printf("%s %s%s, %s frames: %zu frames in %.1f s, a person in %d, %d detector runs, %d ghosts rejected, %d dips, "
                "%d frames with the sides put back -> %s\n",
                label.c_str(), order.c_str(), idleLooks ? " idle" : "", frames.c_str(), jpegs.size(),
                (Ms() - started) / 1000, found, detections, ghosts, dips, swaps, outPath.c_str());
    decode.Print("decode (JPEG)");
    if (frames != "rgba") convert.Print("into NV12 (and back)");
    look.Print("detector look");
    crop.Print("landmark crop");
    run.Print("landmark run (NPU stage)");
    frame.Print("frame (no decode)");
    return 0;
}

// --people 2 [--rate R] [--twin]: the two-person engine (pose_npu.h) on the first picture: who it follows after the
// given frames, then the app's two threads (crops here, NPU runs on a worker, like PoseEngine.submit) as fast as they
// go for N frames: the frame period with two people followed is what a 30 fps camera has to fit into.
static int RunPeople(PoseNpu& npu, const Picture& p, int frames, int loops) {
    tundu::Rgba img{p.pixels.data(), p.width, p.height, p.width * 4};
    tundu::Frame fr;
    npu.Reset();
    int64_t t = 1;
    for (int f = 0; f < std::max(1, frames); f++)
        if (!npu.Process(img, t += 33333333, &fr)) {
            std::fprintf(stderr, "%s: %s\n", p.name.c_str(), npu.Error().c_str());
            return 1;
        }
    std::printf("%s: %d followed after %d frames (max %d), detector %s\n", p.name.c_str(), fr.followed, frames,
                npu.MaxPeople(), fr.detected ? "ran" : "not run");
    for (int k = 0; k < fr.count; k++) {
        const tundu::Pose& q = fr.people[k];
        std::printf("  track %d: found %d, score %.3f, hips (%.0f, %.0f) px, crop %.0f px, nose (%.0f, %.0f)\n", q.track,
                    q.found, q.score, q.roi[0], q.roi[1], q.roi[2], q.lm[0][0] * p.width, q.lm[0][1] * p.height);
    }
    // the app's pipeline: Prepare here, RunJob on the worker, as fast as possible
    Stat period, npuPart, runs;
    std::thread worker;
    tundu::Frame done;
    double last = Ms();
    int jobs = 0, people = 0;
    for (int k = 0; k < loops; k++) {
        const int slot = npu.Prepare(img, t += 33333333);
        if (worker.joinable()) {
            worker.join();
            npuPart.Add(done.totalMs);
            runs.Add(done.count);
            people += done.Found();
            jobs++;
        }
        const double now = Ms();
        if (k > 0) period.Add(now - last);
        last = now;
        if (slot < 0) {
            npu.Process(img, t, &fr);
            continue;
        }
        worker = std::thread([&npu, slot, &done] { npu.RunJob(slot, &done); });
    }
    if (worker.joinable()) worker.join();
    std::printf("  pipelined, %d frames: %d jobs, %.2f people per job\n", loops, jobs, jobs ? double(people) / jobs : 0.0);
    period.Print("frame period");
    npuPart.Print("NPU thread per frame");
    runs.Print("landmark runs per frame");
    return 0;
}

// --people N --clip (see the top of the file). focusLeft > 0: the person on the picture's left half has the focus
// (PoseNpu::SetFocus) with that share of the runs, the whole clip (what a game does for the player who has to move).
static int RunClipPeople(PoseNpu& npu, const std::string& label, const std::string& outDir, const std::string& clipPath,
                         float focusLeft, const std::string& frames) {
    ClipPicture pic;
    pic.kind = frames;
    const std::vector<uint8_t> data = ReadFile(clipPath);
    const auto jpegs = SplitJpegs(data);
    std::vector<double> times = CaptureTimes(clipPath.substr(0, clipPath.rfind('.')) + ".log");
    if (times.size() < jpegs.size()) {
        times.clear();
        for (size_t i = 0; i < jpegs.size(); i++) times.push_back(i / 30.0);
    }
    const std::string base = clipPath.substr(clipPath.find_last_of('/') + 1);
    const std::string stem = outDir + "/" + base.substr(0, base.rfind('.')) + "." + label;
    FILE* trace = std::fopen((stem + ".people.txt").c_str(), "w");
    FILE* out = std::fopen((stem + ".jsonl").c_str(), "w");
    if (!trace || !out || jpegs.empty()) {
        std::fprintf(stderr, "can't read %s or write %s\n", clipPath.c_str(), stem.c_str());
        return 2;
    }
    int withPose = 0, poses = 0, ended = 0, ghosts = 0, detections = 0, dips = 0, tracks = 0, two = 0, runs = 0, backoff = 0;
    Frame picture;
    for (size_t n = 0; n < jpegs.size(); n++) {
        if (!Decode(data.data() + jpegs[n].first, jpegs[n].second, &picture)) continue;
        pic.From(picture);
        const tundu::Rgba img{picture.pixels.data(), picture.width, picture.height, picture.stride};
        const double seconds = times[n] - times[0];
        tundu::Frame f;
        pic.Process(npu, img, (int64_t)std::llround(seconds * 1e9) + 1, &f);
        detections += f.detected;
        ended += f.lost;
        ghosts += f.rejected;
        dips += f.coasting;
        runs += f.count;
        two += f.followed >= 2;
        backoff += f.backingOff;
        int found = 0;
        std::fprintf(trace, "%zu %c", n, f.detected ? 'd' : f.backingOff ? 'b' : '-');
        for (int k = 0; k < f.count; k++) {
            const Pose& p = f.people[k];
            found += p.found;
            tracks = std::max(tracks, p.track);
            std::fprintf(trace, " %d%c%.2f", p.track, p.found ? 'f' : p.coasting ? 'c' : 'x', p.score);
            if (p.found) WriteLine(out, label, (int)n, seconds, picture.width, picture.height, p, p.track);
            if (p.found && focusLeft > 0 && p.lm[23][0] + p.lm[24][0] < 1.f) npu.SetFocus(p.track, focusLeft);
        }
        std::fprintf(trace, " | %d\n", f.followed);
        withPose += found > 0;
        poses += found;
    }
    std::fclose(trace);
    std::fclose(out);
    std::printf("%s people: %zu frames, a pose in %d (%d poses, %d landmark runs), %d tracks started, %d ended by a low "
                "score or as another's double, %d ghosts rejected, %d dips, %d detector runs, %d frames backing off, two "
                "followed after %d frames -> %s.people.txt\n", label.c_str(), jpegs.size(), withPose, poses, runs, tracks,
                ended, ghosts, dips, detections, backoff, two, stem.c_str());
    return 0;
}

// --bench (see the top of the file).
static int Bench(int argc, char** argv) {
    int loops = 50;
    std::vector<std::string> models;
    for (int i = 2; i < argc; i++) {
        if (!std::strcmp(argv[i], "--loops") && i + 1 < argc) loops = std::atoi(argv[++i]);
        else models.push_back(argv[i]);
    }
    for (const auto& path : models) {
        FILE* f = std::fopen(path.c_str(), "rb");
        if (!f) {
            std::fprintf(stderr, "%s: can't open\n", path.c_str());
            continue;
        }
        std::fseek(f, 0, SEEK_END);
        std::vector<uint8_t> data((size_t)std::ftell(f));
        std::fseek(f, 0, SEEK_SET);
        size_t got = std::fread(data.data(), 1, data.size(), f);
        std::fclose(f);
        rknn_context ctx = 0;
        if (got != data.size() || rknn_init(&ctx, data.data(), (uint32_t)data.size(), 0, nullptr) != RKNN_SUCC) {
            std::fprintf(stderr, "%s: rknn_init failed\n", path.c_str());
            continue;
        }
        rknn_input_output_num io{};
        rknn_query(ctx, RKNN_QUERY_IN_OUT_NUM, &io, sizeof(io));
        rknn_tensor_attr in{};
        in.index = 0;
        rknn_query(ctx, RKNN_QUERY_INPUT_ATTR, &in, sizeof(in));
        std::vector<uint8_t> picture(in.n_elems, 128);
        std::vector<double> whole, run;
        for (int k = 0; k < loops + 5; k++) {
            rknn_input input{};
            input.index = 0;
            input.type = RKNN_TENSOR_UINT8;
            input.fmt = RKNN_TENSOR_NHWC;
            input.size = (uint32_t)picture.size();
            input.buf = picture.data();
            std::vector<rknn_output> outs(io.n_output);
            for (auto& o : outs) o.want_float = 1;
            const auto t0 = std::chrono::steady_clock::now();
            rknn_inputs_set(ctx, 1, &input);
            rknn_run(ctx, nullptr);
            rknn_outputs_get(ctx, io.n_output, outs.data(), nullptr);
            const auto t1 = std::chrono::steady_clock::now();
            rknn_outputs_release(ctx, io.n_output, outs.data());
            rknn_perf_run perf{};
            if (k < 5) continue;   // warm-up
            whole.push_back(std::chrono::duration<double, std::milli>(t1 - t0).count());
            run.push_back(rknn_query(ctx, RKNN_QUERY_PERF_RUN, &perf, sizeof(perf)) == 0 ? perf.run_duration / 1000.0 : -1);
        }
        std::sort(whole.begin(), whole.end());
        std::sort(run.begin(), run.end());
        std::printf("%s: input %u x %u x %u, %u outputs; NPU run %.1f ms, with input and float outputs %.1f ms (median of %d)\n",
                    path.c_str(), in.dims[1], in.dims[2], in.dims[3], io.n_output, run[run.size() / 2],
                    whole[whole.size() / 2], loops);
        rknn_destroy(ctx);
    }
    return 0;
}

// The YUV half of --selftest (2026-12-03): the conversion's definition against libyuv's own NEON steps, the ARM rows
// against the plain C and the definition, and every reader of the camera's YUV (the game's picture, the detector's eye,
// the landmark crop) against the same reader of the RGBA frame CameraX would have made of it.
template <typename Now, typename Fill>
static bool SelfTestYuv(const Now& now, const Fill& fill, int runs) {
    bool ok = true;
    // CameraX's libyuv rows (row_neon64.cc NVTORGB + RGBTORGB8): unsigned 16 bits, the subtraction floored at 0, the
    // narrowing shift saturating at 255; for every Y, U, V
    long wrong = 0;
    for (int y = 0; y < 256; y++)
        for (int u = 0; u < 256; u++)
            for (int v = 0; v < 256; v++) {
                uint8_t rgb[3];
                tundu::YuvPixel(y, u, v, rgb);
                const uint32_t y1 = (uint32_t(y * 0x0101) * 16320u) >> 16;
                const auto steps = [](uint32_t plus, uint32_t minus) {
                    return std::min<uint32_t>((plus > minus ? plus - minus : 0) >> 6, 255);
                };
                wrong += rgb[0] != steps(y1 + 90u * v, 11488);
                wrong += rgb[1] != steps(y1 + 8736, 22u * u + 46u * v);
                wrong += rgb[2] != steps(y1 + 113u * u, 14432);
            }
    std::printf("YUV to RGB: the definition %s libyuv's NEON steps for all 16777216 Y, U, V\n",
                wrong ? "DIFFERS FROM" : "=");
    ok = ok && wrong == 0;

    const auto cpu = [] {   // the whole process's CPU time: the crop runs on two threads
        timespec t;
        clock_gettime(CLOCK_PROCESS_CPUTIME_ID, &t);
        return t.tv_sec * 1e3 + t.tv_nsec * 1e-6;
    };
    const char* names[] = {"NV12", "NV21", "I420", "U, V apart"};
    const int sizes[][2] = {{1024, 768}, {1001, 767}};
    for (const auto& size : sizes) {
        const int W = size[0], H = size[1], stride = W * 4 + 64;
        for (int layout = 0; layout < 4; layout++) {
            YuvFrame f;
            LayOut(W, H, layout, &f);
            fill(f.luma, 0);
            fill(f.chroma, 0);
            std::vector<uint8_t> def((size_t)stride * H, 0);
            ToRgba(f.yuv, def.data(), stride);
            const tundu::Rgba rgba{def.data(), W, H, stride};
            // the rows, whole and in pieces with odd ends (a crop's area starts and ends anywhere); nothing written
            // outside a piece
            tundu::YuvRows fastRows, plainRows;
            plainRows.Simd(false);
            const int pieces[][4] = {{0, 0, W, H}, {1, 3, 38, 9}, {0, 0, 17, 2}, {W - 33, H - 5, W, H}, {5, 6, W - 7, 30}};
            long off = 0;
            for (const auto& piece : pieces)
                for (const tundu::YuvRows* rows : {&fastRows, &plainRows}) {
                    std::vector<uint8_t> out((size_t)stride * H, 0xA5);
                    rows->Rect(f.yuv, piece[0], piece[1], piece[2], piece[3], out.data(), stride);
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W * 4 + 64; x++) {
                            const size_t i = (size_t)y * stride + x;
                            const bool in = y >= piece[1] && y < piece[3] && x >= piece[0] * 4 && x < piece[2] * 4;
                            off += in ? out[i] != def[i] : out[i] != 0xA5;
                        }
                }
            double tFast = 0, tPlain = 0;
            if (layout < 3) {
                std::vector<uint8_t> out((size_t)stride * H);
                const double t0 = now();
                for (int i = 0; i < runs; i++) fastRows.Rect(f.yuv, 0, 0, W, H, out.data(), stride);
                const double t1 = now();
                for (int i = 0; i < runs; i++) plainRows.Rect(f.yuv, 0, 0, W, H, out.data(), stride);
                tFast = (t1 - t0) / runs;
                tPlain = (now() - t1) / runs;
            }
            std::printf("YUV rows %4d x %3d %-10s: ARM and plain C %s the definition (%ld bytes off)", W, H, names[layout],
                        off ? "DIFFER FROM" : "=", off);
            if (layout < 3) std::printf(", the whole frame %.2f ms of CPU (plain C %.2f)", tFast, tPlain);
            std::printf("\n");
            ok = ok && off == 0;
            if (layout != 0 && W != 1024) continue;   // the readers on NV12 (the box camera's), and every layout at 1024

            // the game's picture: the camera's size and half of it
            for (int half = 0; half < 2; half++) {
                const int w = half ? W / 2 : W, h = half ? H / 2 : H;
                tundu::FrameScaler fromYuv, fromYuvPlain, fromRgba;
                fromYuvPlain.Simd(false);
                std::vector<uint8_t> a((size_t)w * h * 4, 1), b((size_t)w * h * 4, 2), c((size_t)w * h * 4, 3);
                const bool ran = fromYuv.Run(f.yuv, a.data(), w, h) && fromYuvPlain.Run(f.yuv, b.data(), w, h) &&
                                 fromRgba.Run(def.data(), W, H, stride, c.data(), w, h);
                const bool same = ran && a == c && b == c;
                const double t0 = now();
                for (int i = 0; i < runs; i++) fromYuv.Run(f.yuv, a.data(), w, h);
                const double t1 = now();
                for (int i = 0; i < runs; i++) fromRgba.Run(def.data(), W, H, stride, c.data(), w, h);
                const double t2 = now();
                std::printf("  game's picture -> %4d x %3d: from YUV (ARM, plain C) %s from RGBA, %.2f ms of CPU a frame "
                            "(from RGBA %.2f)\n", w, h, same ? "=" : "DIFFERS FROM", (t1 - t0) / runs, (t2 - t1) / runs);
                ok = ok && same;
            }

            // the detector's eye: six looks (the newest alone and the average by turns), dark frames among them (the
            // gamma; random chroma on a dark luma: the clamping)
            {
                const int size = 224;
                tundu::DetectorEye fromYuv(size), fromYuvPlain(size), fromRgba(size);
                fromYuvPlain.Simd(false);
                bool same = true;
                for (int i = 0; i < 6; i++) {
                    fill(f.luma, i % 3 == 2 ? 3 : 0);
                    fill(f.chroma, 0);
                    ToRgba(f.yuv, def.data(), stride);
                    float box[3];
                    const int64_t ns = (int64_t)(i + 1) * 33333333;
                    const uint8_t* a = fromYuv.Look(f.yuv, ns, box);
                    const std::vector<uint8_t> kept(a, a + (size_t)size * size * 3);
                    const uint8_t* b = fromYuvPlain.Look(f.yuv, ns, box);
                    const std::vector<uint8_t> keptPlain(b, b + kept.size());
                    same = same && !std::memcmp(kept.data(), fromRgba.Look(rgba, ns, box), kept.size()) &&
                           kept == keptPlain;
                }
                const double t0 = now();
                for (int i = 0; i < runs; i++) fromYuv.Watch(f.yuv, 1000000000 + i);
                const double t1 = now();
                for (int i = 0; i < runs; i++) fromRgba.Watch(rgba, 1000000000 + i);
                const double t2 = now();
                std::printf("  detector's eye -> %d: from YUV (ARM, plain C) %s from RGBA, %.2f ms of CPU a frame (from "
                            "RGBA %.2f)\n", size, same ? "=" : "DIFFERS FROM", (t1 - t0) / runs, (t2 - t1) / runs);
                ok = ok && same;
            }

            // the landmark crop: a standing player, turned, past every edge, bigger than the picture, outside it, small;
            // the converted area's surroundings poisoned first (the crop must read nothing else)
            {
                const float rois[][4] = {{W * 0.5f, H * 0.55f, H * 0.9f, 0.f},   {W * 0.4f, H * 0.5f, H * 0.6f, 0.52f},
                                         {W * 0.05f, H * 0.5f, H * 0.7f, -0.2f}, {W * 0.97f, H * 0.9f, H * 1.4f, 3.f},
                                         {W * 0.5f, H * 0.1f, H * 2.5f, 1.2f},   {W * 1.6f, H * 0.5f, H * 0.5f, 0.f},
                                         {W * 0.3f, -H * 0.4f, H * 0.3f, 0.f},   {W * 0.6f, H * 0.4f, 40.f, 0.7f}};
                const size_t crop = 256 * 256 * 3;
                std::vector<uint8_t> a(crop), b(crop), c(crop);
                tundu::CropScratch scratch, scratchPlain;
                // the crop's pictures poisoned: a byte the warp reads that wasn't converted for this crop shows
                const auto poison = [&](tundu::CropScratch& s, uint8_t value) {
                    for (auto& picture : s.picture) picture.assign((size_t)W * H * 4, value);
                };
                int differing = 0;
                for (const auto& roi : rois) {
                    poison(scratch, 0x5A);
                    poison(scratchPlain, 0xC3);
                    PoseNpu::CropRgb(rgba, roi, a.data());
                    PoseNpu::CropRgb(f.yuv, roi, b.data(), &scratch, true);
                    PoseNpu::CropRgb(f.yuv, roi, c.data(), &scratchPlain, false);
                    differing += a != b || a != c;
                }
                double tRgba[2], tYuv[2];   // CPU (both threads), wall
                const auto timed = [&](double* t, const std::function<void()>& crop) {
                    const double c0 = cpu(), w0 = Ms();
                    for (int i = 0; i < runs; i++) crop();
                    t[0] = (cpu() - c0) / runs;
                    t[1] = (Ms() - w0) / runs;
                };
                timed(tRgba, [&] { PoseNpu::CropRgb(rgba, rois[0], a.data()); });
                timed(tYuv, [&] { PoseNpu::CropRgb(f.yuv, rois[0], b.data(), &scratch, true); });
                std::printf("  landmark crop: from YUV (ARM, plain C) %s from RGBA in %d of %zu crops; a standing "
                            "player's: %.2f ms of CPU, %.2f ms long (from RGBA %.2f, %.2f)\n",
                            differing ? "DIFFERS FROM" : "=", int(sizeof(rois) / sizeof(rois[0])) - differing,
                            sizeof(rois) / sizeof(rois[0]), tYuv[0], tYuv[1], tRgba[0], tRgba[1]);
                ok = ok && differing == 0;

                // the same crops as the NPU's float16 input (what the app hands the NPU): from YUV (ARM, plain C)
                // against from RGBA, and timed as the app before (RGBA) and since 2026-12-03 (YUV)
                const size_t halves = 256 * 256 * 3;
                std::vector<uint16_t> ha(halves), hc(halves), hd(halves);
                int halfDiffering = 0;
                for (const auto& roi : rois) {
                    poison(scratch, 0x5A);
                    poison(scratchPlain, 0xC3);
                    PoseNpu::CropHalf(rgba, roi, ha.data());
                    PoseNpu::CropHalf(f.yuv, roi, hc.data(), &scratch, true);
                    PoseNpu::CropHalf(f.yuv, roi, hd.data(), &scratchPlain, false);
                    halfDiffering += ha != hc || ha != hd;
                }
                double tBefore[2], tAfter[2];
                timed(tBefore, [&] { PoseNpu::CropHalf(rgba, rois[0], ha.data()); });
                timed(tAfter, [&] { PoseNpu::CropHalf(f.yuv, rois[0], hc.data(), &scratch, true); });
                std::printf("  NPU's float16 crop: from YUV (ARM, plain C) %s from RGBA in %d of %zu crops; a standing "
                            "player's: %.2f ms of CPU, %.2f ms long (from RGBA %.2f, %.2f)\n",
                            halfDiffering ? "DIFFERS FROM" : "=", int(sizeof(rois) / sizeof(rois[0])) - halfDiffering,
                            sizeof(rois) / sizeof(rois[0]), tAfter[0], tAfter[1], tBefore[0], tBefore[1]);
                ok = ok && halfDiffering == 0;
            }
        }
    }
    return ok;
}

// --selftest (see the top of the file). Random pictures: every byte differs from its neighbours, so a wrong pixel, row
// or rounding shows.
static int SelfTest() {
    // this thread's own CPU time: a game may be running beside the test
    const auto now = [] {
        timespec t;
        clock_gettime(CLOCK_THREAD_CPUTIME_ID, &t);
        return t.tv_sec * 1e3 + t.tv_nsec * 1e-6;
    };
    const int runs = 40;
    uint32_t seed = 12345;
    const auto fill = [&](std::vector<uint8_t>& frame, int shift) {
        for (auto& b : frame) {
            seed = seed * 1664525u + 1013904223u;
            b = uint8_t((seed >> 24) >> shift);
        }
    };
    bool ok = true;

    // the size a game gets for the width it wants: the camera's own or half of it
    const int rule[][5] = {{1024, 768, 1024, 1024, 768}, {1024, 768, 640, 512, 384}, {1024, 768, 2000, 1024, 768},
                           {1024, 768, 683, 1024, 768}, {1024, 768, 160, 512, 384}, {1280, 1024, 640, 640, 512},
                           {1280, 1024, 1024, 1280, 1024}, {640, 480, 640, 640, 480}, {1921, 1081, 640, 960, 540}};
    for (const auto& r : rule) {
        int w, h;
        tundu::SharedSize(r[0], r[1], r[2], &w, &h);
        if (w != r[3] || h != r[4]) {
            std::printf("size rule: a %d x %d camera, %d wanted: %d x %d, expected %d x %d\n", r[0], r[1], r[2], w, h, r[3], r[4]);
            ok = false;
        }
    }

    // the picture for the game: the box camera's size, and an odd one (the loops' tails)
    const int cameras[][2] = {{1024, 768}, {1001, 767}};
    for (const auto& camera : cameras) {
        const int W = camera[0], H = camera[1], stride = W * 4 + 64;
        std::vector<uint8_t> frame((size_t)stride * H);
        fill(frame, 0);
        for (int half = 0; half < 2; half++) {
            const int w = half ? W / 2 : W, h = half ? H / 2 : H;
            std::vector<uint8_t> fast((size_t)w * h * 4, 7), plain((size_t)w * h * 4, 9);
            tundu::FrameScaler a, b;
            b.Simd(false);
            const bool ran = a.Run(frame.data(), W, H, stride, fast.data(), w, h)
                          && b.Run(frame.data(), W, H, stride, plain.data(), w, h);
            const bool same = ran && fast == plain;
            // and against the definition: the picture's own pixels, or the rounded average of each 2 x 2, flipped, opaque
            int wrong = 0;
            for (int y = 0; y < h; y++) {
                for (int x = 0; x < w; x++) {
                    const uint8_t* o = plain.data() + ((size_t)(h - 1 - y) * w + x) * 4;
                    if (o[3] != 255) wrong++;
                    for (int k = 0; k < 3; k++) {
                        int want;
                        if (!half) {
                            want = frame[(size_t)y * stride + (size_t)x * 4 + k];
                        } else {
                            const uint8_t* p = frame.data() + (size_t)(2 * y) * stride + (size_t)(2 * x) * 4 + k;
                            want = (p[0] + p[4] + p[stride] + p[stride + 4] + 2) >> 2;
                        }
                        if (want != o[k]) wrong++;
                    }
                }
            }
            const double t0 = now();
            for (int i = 0; i < runs; i++) a.Run(frame.data(), W, H, stride, fast.data(), w, h);
            const double t1 = now();
            for (int i = 0; i < runs; i++) b.Run(frame.data(), W, H, stride, plain.data(), w, h);
            const double t2 = now();
            std::printf("camera picture %4d x %3d -> %4d x %3d: ARM %s plain C, %d bytes off the definition, "
                        "%.2f ms of CPU a frame (plain C %.2f)\n", W, H, w, h, same ? "=" : "DIFFERS FROM", wrong,
                        (t1 - t0) / runs, (t2 - t1) / runs);
            ok = ok && same && wrong == 0;
        }
        tundu::FrameScaler other;
        std::vector<uint8_t> out((size_t)W * H * 4);
        if (other.Run(frame.data(), W, H, stride, out.data(), W * 5 / 8, H * 5 / 8)) {
            std::printf("camera picture: a size that is neither the camera's nor half of it was made\n");
            ok = false;
        }
    }

    // the detector's eye: six looks (the newest alone and the average by turns), dark pictures among them (the gamma),
    // for the box camera's size (4 x 4 blocks: the ARM code) and others (plain C either way)
    const int eyes[][2] = {{1024, 768}, {1280, 1024}, {640, 480}};
    for (const auto& camera : eyes) {
        const int W = camera[0], H = camera[1], stride = W * 4 + 64, size = 224;
        std::vector<uint8_t> frame((size_t)stride * H);
        tundu::DetectorEye fastEye(size), plainEye(size);
        plainEye.Simd(false);
        bool same = true;
        for (int i = 0; i < 6; i++) {
            fill(frame, i % 3 == 2 ? 3 : 0);
            const tundu::Rgba image{frame.data(), W, H, stride};
            float box[3];
            const int64_t ns = (int64_t)(i + 1) * 33333333;
            const uint8_t* a = fastEye.Look(image, ns, box);
            const std::vector<uint8_t> kept(a, a + (size_t)size * size * 3);
            same = same && !std::memcmp(kept.data(), plainEye.Look(image, ns, box), kept.size());
        }
        const tundu::Rgba image{frame.data(), W, H, stride};
        const double t0 = now();
        for (int i = 0; i < runs; i++) fastEye.Watch(image, 1000000000 + i);
        const double t1 = now();
        for (int i = 0; i < runs; i++) plainEye.Watch(image, 1000000000 + i);
        const double t2 = now();
        std::printf("detector's eye %4d x %4d -> %d: ARM %s plain C, %.2f ms of CPU a frame (plain C %.2f)\n", W, H, size,
                    same ? "=" : "DIFFERS FROM", (t1 - t0) / runs, (t2 - t1) / runs);
        ok = ok && same;
    }
    ok = SelfTestYuv(now, fill, runs) && ok;
    std::printf(ok ? "selftest OK\n" : "selftest FAILED\n");
    return ok ? 0 : 1;
}

int main(int argc, char** argv) {
    if (argc >= 2 && !std::strcmp(argv[1], "--selftest")) return SelfTest();
    if (argc >= 2 && !std::strcmp(argv[1], "--bench")) return Bench(argc, argv);
    if (argc < 6) {
        std::fprintf(stderr, "usage: %s <detector.rknn> <landmarks.rknn> <label> <out_dir> <name.WxH.rgba>... [--loops N]\n", argv[0]);
        return 2;
    }
    int loops = 50, frames = 1, people = 1;
    bool peopleGiven = false;   // --people 1 --clip: the one-player engine with RunClipPeople's frame-by-frame account
    float rate = 0, focusLeft = 0;
    bool perf = false, crop = false, twin = false, idle = false;
    std::string clip, order = "serial", kind = "rgba";
    std::vector<Picture> pictures;
    for (int i = 5; i < argc; i++) {
        if (!std::strcmp(argv[i], "--people") && i + 1 < argc) {
            people = std::atoi(argv[++i]);
            peopleGiven = true;
            continue;
        }
        if (!std::strcmp(argv[i], "--rate") && i + 1 < argc) {
            rate = (float)std::atof(argv[++i]);
            continue;
        }
        if (!std::strcmp(argv[i], "--focus-left") && i + 1 < argc) {
            focusLeft = (float)std::atof(argv[++i]);
            continue;
        }
        if (!std::strcmp(argv[i], "--twin")) {
            twin = true;
            continue;
        }
        if (!std::strcmp(argv[i], "--idle")) {
            idle = true;
            continue;
        }
        if (!std::strcmp(argv[i], "--yuv") || !std::strcmp(argv[i], "--yuvrgba")) {
            kind = argv[i] + 2;
            continue;
        }
        if (!std::strcmp(argv[i], "--clip") && i + 1 < argc) {
            clip = argv[++i];
            continue;
        }
        if (!std::strcmp(argv[i], "--order") && i + 1 < argc) {
            order = argv[++i];
            continue;
        }
        if (!std::strcmp(argv[i], "--loops") && i + 1 < argc) {
            loops = std::atoi(argv[++i]);
            continue;
        }
        if (!std::strcmp(argv[i], "--crop")) {
            crop = true;
            continue;
        }
        if (!std::strcmp(argv[i], "--perf")) {  // RKNN's per-layer report into <out_dir>/<label>.perf.txt (slower runs)
            perf = true;
            continue;
        }
        if (!std::strcmp(argv[i], "--frames") && i + 1 < argc) {
            frames = std::atoi(argv[++i]);
            continue;
        }
        Picture p;
        if (!LoadPicture(argv[i], &p)) {
            std::fprintf(stderr, "can't read %s\n", argv[i]);
            return 2;
        }
        pictures.push_back(std::move(p));
    }
    std::vector<uint8_t> det = ReadFile(argv[1]), lm = ReadFile(argv[2]);
    PoseNpu npu;
    if (det.empty() || lm.empty() ||
        !npu.Load(det.data(), det.size(), lm.data(), lm.size(), perf ? RKNN_FLAG_COLLECT_PERF_MASK : 0)) {
        std::fprintf(stderr, "load failed: %s\n", npu.Error().c_str());
        return 1;
    }
    std::printf("%s\n", npu.Versions().c_str());
    if (!clip.empty() && (people > 1 || peopleGiven)) {
        npu.SetPeople(people, rate, twin);
        return RunClipPeople(npu, argv[3], argv[4], clip, focusLeft, kind);
    }
    if (!clip.empty()) return RunClip(npu, argv[3], argv[4], clip, order, idle, kind);
    if (people > 1 || twin) {
        npu.SetPeople(people, rate, twin);
        int status = 0;
        for (const Picture& p : pictures) status |= RunPeople(npu, p, frames, loops);
        return status;
    }
    const std::string label = argv[3], outDir = argv[4];
    Pose pose;
    for (const Picture& p : pictures) {
        npu.Reset();
        tundu::Rgba img{p.pixels.data(), p.width, p.height, p.width * 4};
        if (crop) {
            const float whole[4] = {p.width * 0.5f, p.height * 0.5f, (float)p.width, 0.f};
            if (!npu.LandmarksAt(img, whole, &pose)) {
                std::fprintf(stderr, "%s: %s\n", p.name.c_str(), npu.Error().c_str());
                return 1;
            }
            WriteJson(outDir + "/" + p.name + "." + label + ".json", pose, p);
            continue;
        }
        for (int f = 0; f < frames; f++)
            if (!npu.Process(img, 1 + f * 33333333LL, &pose)) {
                std::fprintf(stderr, "%s: %s\n", p.name.c_str(), npu.Error().c_str());
                return 1;
            }
        std::printf("%s: found %d, score %.3f, detector %.1f ms, landmarks %.1f ms\n", p.name.c_str(), pose.found,
                    pose.score, pose.detectMs, pose.landmarkMs);
        WriteJson(outDir + "/" + p.name + "." + label + ".json", pose, p);
    }
    if (pictures.empty() || loops <= 0 || crop) return 0;
    const Picture& p = pictures[0];
    tundu::Rgba img{p.pixels.data(), p.width, p.height, p.width * 4};
    Stat det1, lm1, total1, lm2, total2;
    int64_t t = 1;
    for (int k = 0; k < loops; k++) {  // nobody tracked: the detector, then the landmarks, every frame
        npu.Reset();
        npu.Process(img, t += 33333333, &pose);
        det1.Add(pose.detectMs);
        lm1.Add(pose.landmarkMs);
        total1.Add(pose.totalMs);
    }
    npu.Reset();
    npu.Process(img, t += 33333333, &pose);
    for (int k = 0; k < loops; k++) {  // tracking: the landmarks only
        npu.Process(img, t += 33333333, &pose);
        lm2.Add(pose.landmarkMs);
        total2.Add(pose.totalMs);
    }
    std::printf("%s on %s (%dx%d):\n", label.c_str(), p.name.c_str(), p.width, p.height);
    det1.Print("detector");
    lm1.Print("landmarks");
    total1.Print("detector + landmarks");
    lm2.Print("tracking: landmarks");
    total2.Print("tracking: frame total");
    npu.Reset();
    npu.Process(img, t += 33333333, &pose);  // a frame with both models, for the breakdown
    std::printf("  last frame: %s\n", npu.Profile().c_str());
    if (perf) {
        FILE* f = std::fopen((outDir + "/" + label + ".perf.txt").c_str(), "w");
        if (f) {
            std::string detail = npu.PerfDetail();
            std::fwrite(detail.data(), 1, detail.size(), f);
            std::fclose(f);
        }
    }
    return 0;
}
