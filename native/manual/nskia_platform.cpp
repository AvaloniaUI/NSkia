// SkFontMgr.Default: the font manager of each platform.
#include "nskia_common.h"

#include "include/core/SkFontMgr.h"

#if defined(SK_FONTMGR_CORETEXT_AVAILABLE)
#include "include/ports/SkFontMgr_mac_ct.h"
#elif defined(SK_FONTMGR_DIRECTWRITE_AVAILABLE)
#include "include/ports/SkTypeface_win.h"
#elif defined(__ANDROID__)
#include "include/ports/SkFontMgr_android.h"
#include "include/ports/SkFontScanner_FreeType.h"
#elif defined(SK_FONTMGR_FONTCONFIG_AVAILABLE)
#include "include/ports/SkFontMgr_fontconfig.h"
#include "include/ports/SkFontScanner_FreeType.h"
#else
#include "include/core/SkData.h"
#include "include/ports/SkFontMgr_data.h"
#endif

#if defined(__EMSCRIPTEN__)
extern "C" const unsigned char nskia_default_font[];
extern "C" const size_t nskia_default_font_size;
#endif

extern "C" NSKIA_API SkFontMgr* nskia_SkFontMgr_platform() noexcept {
#if defined(SK_FONTMGR_CORETEXT_AVAILABLE)
    return SkFontMgr_New_CoreText(nullptr).release();
#elif defined(SK_FONTMGR_DIRECTWRITE_AVAILABLE)
    return SkFontMgr_New_DirectWrite().release();
#elif defined(__ANDROID__)
    return SkFontMgr_New_Android(nullptr, SkFontScanner_Make_FreeType()).release();
#elif defined(SK_FONTMGR_FONTCONFIG_AVAILABLE)
    return SkFontMgr_New_FontConfig(nullptr, SkFontScanner_Make_FreeType()).release();
#elif defined(__EMSCRIPTEN__)
    sk_sp<SkData> font = SkData::MakeWithoutCopy(nskia_default_font, nskia_default_font_size);
    return SkFontMgr_New_Custom_Data(SkSpan<sk_sp<SkData>>(&font, 1)).release();
#else
    return SkFontMgr_New_Custom_Data(SkSpan<sk_sp<SkData>>()).release();
#endif
}
