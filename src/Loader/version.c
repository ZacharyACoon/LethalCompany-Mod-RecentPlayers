// Recent Players standalone loader.
//
// Built as version.dll and placed next to "Lethal Company.exe". UnityPlayer.dll imports
// VERSION.dll, so Windows loads this file first; every export is passed through to the real
// System32\version.dll. A background thread waits until Unity's Mono runtime has loaded the
// game's scripts, then loads the newest
//   <game>\mod_zacharyacoon_recent-players_v*.dll
// and calls RecentPlayers.Standalone.Entry.Start().
//
// It does not hook anything and does not use BepInEx, so it works with or without BepInEx
// (which uses winhttp.dll) installed.

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stdarg.h>
#include <stdio.h>
#include <wchar.h>

#define LOG_NAME L"zacharyacoon_recent-players_loader.log"
#define MOD_PATTERN L"mod_zacharyacoon_recent-players_v*.dll"
#define ENTRY_NAMESPACE "RecentPlayers.Standalone"
#define ENTRY_CLASS "Entry"
#define ENTRY_METHOD "Start"
#define WAIT_LIMIT_MS (10 * 60 * 1000)

static HMODULE self;
static wchar_t gameDir[MAX_PATH];

// ---------------------------------------------------------------- pass-through exports

static HMODULE realVersion;

static FARPROC Real(const char *name)
{
    if (!realVersion)
    {
        wchar_t path[MAX_PATH];
        UINT n = GetSystemDirectoryW(path, MAX_PATH);
        if (n == 0 || n > MAX_PATH - 20) return NULL;
        wcscat(path, L"\\version.dll");
        realVersion = LoadLibraryW(path);
        if (!realVersion) return NULL;
    }
    return GetProcAddress(realVersion, name);
}

// All version.dll functions take only integer/pointer arguments, so on x64 a pass-through with
// pointer-sized arguments forwards them unchanged.
typedef uintptr_t (WINAPI *Fn8)(uintptr_t, uintptr_t, uintptr_t, uintptr_t,
                                uintptr_t, uintptr_t, uintptr_t, uintptr_t);

#define PASS(name)                                                                       \
    uintptr_t WINAPI Proxy_##name(                                 \
        uintptr_t a, uintptr_t b, uintptr_t c, uintptr_t d,                              \
        uintptr_t e, uintptr_t f, uintptr_t g, uintptr_t h)                              \
    {                                                                                    \
        static Fn8 fn;                                                                   \
        if (!fn) fn = (Fn8)Real(#name);                                                  \
        if (!fn) { SetLastError(ERROR_PROC_NOT_FOUND); return 0; }                       \
        return fn(a, b, c, d, e, f, g, h);                                               \
    }

PASS(GetFileVersionInfoA)
PASS(GetFileVersionInfoByHandle)
PASS(GetFileVersionInfoExA)
PASS(GetFileVersionInfoExW)
PASS(GetFileVersionInfoSizeA)
PASS(GetFileVersionInfoSizeExA)
PASS(GetFileVersionInfoSizeExW)
PASS(GetFileVersionInfoSizeW)
PASS(GetFileVersionInfoW)
PASS(VerFindFileA)
PASS(VerFindFileW)
PASS(VerInstallFileA)
PASS(VerInstallFileW)
PASS(VerLanguageNameA)
PASS(VerLanguageNameW)
PASS(VerQueryValueA)
PASS(VerQueryValueW)

// ---------------------------------------------------------------- log

static void Log(const char *fmt, ...)
{
    wchar_t path[MAX_PATH];
    if (_snwprintf(path, MAX_PATH, L"%ls\\%ls", gameDir, LOG_NAME) < 0) return;
    FILE *f = _wfopen(path, L"a");
    if (!f) return;
    SYSTEMTIME t;
    GetLocalTime(&t);
    fprintf(f, "[%04d-%02d-%02d %02d:%02d:%02d] ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    va_list args;
    va_start(args, fmt);
    vfprintf(f, fmt, args);
    va_end(args);
    fputc('\n', f);
    fclose(f);
}

// ---------------------------------------------------------------- Mono

typedef void *(*mono_get_root_domain_t)(void);
typedef void *(*mono_thread_attach_t)(void *domain);
typedef void (*mono_thread_detach_t)(void *thread);
typedef void *(*mono_image_loaded_t)(const char *name);
typedef void *(*mono_domain_assembly_open_t)(void *domain, const char *path);
typedef void *(*mono_assembly_get_image_t)(void *assembly);
typedef void *(*mono_class_from_name_t)(void *image, const char *ns, const char *name);
typedef void *(*mono_class_get_method_from_name_t)(void *klass, const char *name, int argc);
typedef void *(*mono_runtime_invoke_t)(void *method, void *obj, void **params, void **exc);
typedef void *(*mono_object_to_string_t)(void *obj, void **exc);
typedef char *(*mono_string_to_utf8_t)(void *str);
typedef void (*mono_free_t)(void *p);

#define MONO(name) name##_t name = (name##_t)GetProcAddress(mono, #name)

static BOOL FindNewestMod(wchar_t *out)
{
    wchar_t pattern[MAX_PATH];
    _snwprintf(pattern, MAX_PATH, L"%ls\\%ls", gameDir, MOD_PATTERN);
    WIN32_FIND_DATAW fd;
    HANDLE h = FindFirstFileW(pattern, &fd);
    if (h == INVALID_HANDLE_VALUE) return FALSE;
    FILETIME best = {0};
    BOOL found = FALSE;
    do
    {
        if (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
        if (!found || CompareFileTime(&fd.ftLastWriteTime, &best) > 0)
        {
            best = fd.ftLastWriteTime;
            _snwprintf(out, MAX_PATH, L"%ls\\%ls", gameDir, fd.cFileName);
            found = TRUE;
        }
    } while (FindNextFileW(h, &fd));
    FindClose(h);
    return found;
}

static DWORD WINAPI LoaderThread(LPVOID unused)
{
    (void)unused;

    wchar_t modPath[MAX_PATH];
    if (!FindNewestMod(modPath))
    {
        Log("No %ls found in %ls; nothing to load.", MOD_PATTERN, gameDir);
        return 0;
    }

    // Wait for Mono and for Unity to load the game's scripts (Assembly-CSharp). By then Unity's
    // own setup is done, and any BepInEx preloader has already run.
    HMODULE mono = NULL;
    mono_get_root_domain_t mono_get_root_domain = NULL;
    mono_image_loaded_t mono_image_loaded = NULL;
    DWORD waited = 0;
    for (;; Sleep(20), waited += 20)
    {
        if (waited > WAIT_LIMIT_MS)
        {
            Log("Gave up waiting for the game's scripts to load.");
            return 0;
        }
        if (!mono) mono = GetModuleHandleW(L"mono-2.0-bdwgc.dll");
        if (!mono) continue;
        if (!mono_get_root_domain)
        {
            mono_get_root_domain = (mono_get_root_domain_t)GetProcAddress(mono, "mono_get_root_domain");
            mono_image_loaded = (mono_image_loaded_t)GetProcAddress(mono, "mono_image_loaded");
            if (!mono_get_root_domain || !mono_image_loaded)
            {
                Log("This Mono runtime is missing functions the loader needs.");
                return 0;
            }
        }
        if (mono_get_root_domain() && mono_image_loaded("Assembly-CSharp")) break;
    }

    MONO(mono_thread_attach);
    MONO(mono_thread_detach);
    MONO(mono_domain_assembly_open);
    MONO(mono_assembly_get_image);
    MONO(mono_class_from_name);
    MONO(mono_class_get_method_from_name);
    MONO(mono_runtime_invoke);
    MONO(mono_object_to_string);
    MONO(mono_string_to_utf8);
    MONO(mono_free);
    if (!mono_thread_attach || !mono_domain_assembly_open || !mono_assembly_get_image ||
        !mono_class_from_name || !mono_class_get_method_from_name || !mono_runtime_invoke)
    {
        Log("This Mono runtime is missing functions the loader needs.");
        return 0;
    }

    char modPathUtf8[MAX_PATH * 3];
    if (!WideCharToMultiByte(CP_UTF8, 0, modPath, -1, modPathUtf8, sizeof modPathUtf8, NULL, NULL))
    {
        Log("Could not convert the mod path.");
        return 0;
    }

    void *domain = mono_get_root_domain();
    void *thread = mono_thread_attach(domain);

    void *assembly = mono_domain_assembly_open(domain, modPathUtf8);
    void *image = assembly ? mono_assembly_get_image(assembly) : NULL;
    void *klass = image ? mono_class_from_name(image, ENTRY_NAMESPACE, ENTRY_CLASS) : NULL;
    void *method = klass ? mono_class_get_method_from_name(klass, ENTRY_METHOD, 0) : NULL;
    if (!method)
    {
        Log("Could not find %s.%s.%s() in %s.", ENTRY_NAMESPACE, ENTRY_CLASS, ENTRY_METHOD, modPathUtf8);
    }
    else
    {
        void *exc = NULL;
        mono_runtime_invoke(method, NULL, NULL, &exc);
        if (exc)
        {
            char *text = NULL;
            if (mono_object_to_string && mono_string_to_utf8)
            {
                void *exc2 = NULL;
                void *str = mono_object_to_string(exc, &exc2);
                if (str && !exc2) text = mono_string_to_utf8(str);
            }
            Log("%s threw: %s", modPathUtf8, text ? text : "(no details)");
            if (text && mono_free) mono_free(text);
        }
        else
        {
            Log("Loaded %s", modPathUtf8);
        }
    }

    if (mono_thread_detach && thread) mono_thread_detach(thread);
    return 0;
}

// ---------------------------------------------------------------- entry

static BOOL IsUnityGame(void)
{
    // Only start in the game itself, not in other programs that load this folder's version.dll
    // (such as UnityCrashHandler64.exe): a Unity game has "<exe name>_Data\Managed" beside it.
    wchar_t exe[MAX_PATH];
    DWORD n = GetModuleFileNameW(NULL, exe, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return FALSE;
    wchar_t *dot = wcsrchr(exe, L'.');
    if (dot) *dot = 0;
    wchar_t managed[MAX_PATH];
    if (_snwprintf(managed, MAX_PATH, L"%ls_Data\\Managed", exe) < 0) return FALSE;
    DWORD attr = GetFileAttributesW(managed);
    return attr != INVALID_FILE_ATTRIBUTES && (attr & FILE_ATTRIBUTE_DIRECTORY);
}

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason != DLL_PROCESS_ATTACH) return TRUE;

    self = instance;
    DisableThreadLibraryCalls(instance);

    DWORD n = GetModuleFileNameW(self, gameDir, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return TRUE;
    wchar_t *slash = wcsrchr(gameDir, L'\\');
    if (slash) *slash = 0;

    if (!IsUnityGame()) return TRUE;

    // The thread starts running once Windows has finished loading DLLs.
    HANDLE t = CreateThread(NULL, 0, LoaderThread, NULL, 0, NULL);
    if (t) CloseHandle(t);
    return TRUE;
}
