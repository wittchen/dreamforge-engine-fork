// SPDX-License-Identifier: GPL-3.0-only
// The Windows start program of a Velopack package (tools/velopack/pack.sh puts it in place of Unity's DreamForge.exe).
// Velopack's Setup.exe and Update.exe run the main program with --veloapp-install, --veloapp-updated,
// --veloapp-obsolete or --veloapp-uninstall <version> and wait for it (docs.velopack.io, "Hooks"); Unity's own exe would
// open the game's window each time. This one answers them at once and otherwise does what Unity's exe does: load
// UnityPlayer.dll beside it and call UnityMain, which finds DreamForge_Data by the program's own name. It gives Windows
// what Unity's exe gives besides: the same exports (below, their values from unity_exports.h) and the same manifest
// (launcher.manifest), both read from the build's own exe by unity_exe.py.
// Built on macOS with mingw-w64: x86_64-w64-mingw32-gcc (see pack.sh).
#include <windows.h>
#include <shellapi.h>
#include <wchar.h>
#include "unity_exports.h"

// Laptops with two graphics chips start the game on the fast one (NVIDIA Optimus, AMD PowerXpress).
__declspec(dllexport) DWORD NvOptimusEnablement = UNITY_NV_OPTIMUS_ENABLEMENT;
__declspec(dllexport) int AmdPowerXpressRequestHighPerformance = UNITY_AMD_POWER_XPRESS;
// Windows loads the Direct3D 12 Agility SDK the build carries (D3D12/D3D12Core.dll) instead of the system's.
__declspec(dllexport) UINT D3D12SDKVersion = UNITY_D3D12_SDK_VERSION;
__declspec(dllexport) const char *D3D12SDKPath = UNITY_D3D12_SDK_PATH;

typedef int (WINAPI *UnityMainFunction)(HINSTANCE, HINSTANCE, LPWSTR, int);

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE previous, LPWSTR commandLine, int show)
{
    int count = 0;
    LPWSTR *arguments = CommandLineToArgvW(GetCommandLineW(), &count);
    if (arguments != NULL && count > 1 && wcsncmp(arguments[1], L"--veloapp-", 10) == 0)
        return 0;   // nothing to do on install, update or removal
    if (arguments != NULL) LocalFree(arguments);

    // Velopack's Setup.exe starts the program once right after installing, with VELOPACK_FIRSTRUN set (Update.exe's
    // start after an update sets VELOPACK_RESTART instead and is not asked about). Ask first rather than open the game.
    if (GetEnvironmentVariableW(L"VELOPACK_FIRSTRUN", NULL, 0) > 0)
    {
        SetEnvironmentVariableW(L"VELOPACK_FIRSTRUN", NULL);
        if (MessageBoxW(NULL, L"DreamForge is installed. Start it now?", L"DreamForge",
                        MB_YESNO | MB_ICONQUESTION | MB_SETFOREGROUND) != IDYES)
            return 0;
    }

    HMODULE player = LoadLibraryW(L"UnityPlayer.dll");
    if (player == NULL)
    {
        MessageBoxW(NULL, L"UnityPlayer.dll was not found beside DreamForge.exe.", L"DreamForge", MB_OK | MB_ICONERROR);
        return 1;
    }
    UnityMainFunction unityMain = (UnityMainFunction)GetProcAddress(player, "UnityMain");
    if (unityMain == NULL)
    {
        MessageBoxW(NULL, L"UnityPlayer.dll has no UnityMain.", L"DreamForge", MB_OK | MB_ICONERROR);
        return 1;
    }
    return unityMain(instance, previous, commandLine, show);
}
