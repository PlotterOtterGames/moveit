// The HUD batch drawn without the screen's sRGB encode (HudBatch.GammaBlend, 2026-11-21). On the box (OpenGL ES 3,
// linear colour space) OnGUI draws into an sRGB screen: what a shader writes is encoded on the way in, and translucent
// pieces blend in linear, so a dark panel over a bright scene comes out lighter than the art (painted in gamma) and the
// editor (which blends OnGUI in gamma) show it. Unity's GL.sRGBWrite does nothing on OpenGL ES (measured on the X98K
// Pro: a grey drawn with it off was encoded all the same), but the box's Mali-G52 has GL_EXT_sRGB_write_control: these
// render events (GL.IssuePluginEvent, on Unity's render thread in order with the draws) switch the encode off just for
// the batch's draw and back to what it was after it.
#include <GLES3/gl3.h>

#include <atomic>
#include <cstdint>
#include <cstring>

#ifndef GL_FRAMEBUFFER_SRGB_EXT
#define GL_FRAMEBUFFER_SRGB_EXT 0x8DB9
#endif

namespace {

std::atomic<int> g_control{-1};   // GL_EXT_sRGB_write_control: -1 not looked for yet, 0 no, 1 yes
GLboolean g_was = GL_TRUE;        // the encode before event 0 switched it off (render thread only)

bool HasWriteControl() {
    GLint n = 0;
    glGetIntegerv(GL_NUM_EXTENSIONS, &n);
    for (GLint i = 0; i < n; i++) {
        const char* e = (const char*)glGetStringi(GL_EXTENSIONS, i);
        if (e != nullptr && std::strcmp(e, "GL_EXT_sRGB_write_control") == 0) return true;
    }
    return false;
}

// 0: the encode off (remembering what it was), 1: back to what it was, 2: only look for the extension
void OnSrgbEvent(int id) {
    if (g_control.load() < 0) g_control.store(HasWriteControl() ? 1 : 0);
    if (g_control.load() != 1) return;
    if (id == 0) {
        g_was = glIsEnabled(GL_FRAMEBUFFER_SRGB_EXT);
        glDisable(GL_FRAMEBUFFER_SRGB_EXT);
    } else if (id == 1) {
        if (g_was) glEnable(GL_FRAMEBUFFER_SRGB_EXT);
        else glDisable(GL_FRAMEBUFFER_SRGB_EXT);
    }
}

}  // namespace

extern "C" {

// The render event's callback for GL.IssuePluginEvent (ids above).
__attribute__((visibility("default"))) void* tundu_srgb_write_func() {
    return (void*)&OnSrgbEvent;
}

// Whether the GPU can switch the encode off: -1 until a render event has looked, then 0 or 1.
__attribute__((visibility("default"))) int32_t tundu_srgb_write_control() {
    return g_control.load();
}

}  // extern "C"
