// MozaFFB.dll - kleines DirectInput-Plugin fuer Lenkrad-Eingabe und Force Feedback (Moza R5 und andere DirectInput-Wheels).
// Liest alle angeschlossenen Gamecontroller (Lenkrad, Pedale, Shifter, Handbremse) und steuert auf dem FFB-Geraet
// einen Constant-Force-Effekt (Lenkmoment aus der Fahrphysik) plus einen Damper.
// Bauen: Native\build.bat (MSVC x64) -> Assets\Plugins\x86_64\MozaFFB.dll

#define DIRECTINPUT_VERSION 0x0800
#define WIN32_LEAN_AND_MEAN
#ifndef UNICODE
#define UNICODE
#define _UNICODE
#endif
#include <windows.h>
#include <dinput.h>
#include <vector>
#include <cstdio>
#include <cmath>

#define API extern "C" __declspec(dllexport)

struct Dev
{
    LPDIRECTINPUTDEVICE8W d = nullptr;
    wchar_t name[260] = {};
    GUID product = {};
    bool ffb = false;
    int typ = 0;          // 1 Lenkrad, 2 Gamepad, 0 sonstiges
    bool xinput = false;  // laeuft ueber XInput, wird dort gelesen
    bool exclusive = false;
    DIJOYSTATE2 st = {};
};

static LPDIRECTINPUT8W g_di = nullptr;
static std::vector<Dev> g_devs;
static int g_ffbDev = -1;
static HWND g_hwnd = nullptr;
static LPDIRECTINPUTEFFECT g_const = nullptr;
static LPDIRECTINPUTEFFECT g_damper = nullptr;
static char g_err[512] = "";
static LONG g_lastMag = 0x7fffffff;
static LONG g_lastDamp = -1;

static void SetErr(const char* what, HRESULT hr) { snprintf(g_err, sizeof g_err, "%s (hr=0x%08lX)", what, (unsigned long)hr); }

static BOOL CALLBACK FindWnd(HWND h, LPARAM lp)
{
    DWORD pid = 0;
    GetWindowThreadProcessId(h, &pid);
    if (pid == GetCurrentProcessId() && IsWindowVisible(h) && GetWindow(h, GW_OWNER) == nullptr)
    {
        *(HWND*)lp = h;
        return FALSE;
    }
    return TRUE;
}

static BOOL CALLBACK EnumAxes(LPCDIDEVICEOBJECTINSTANCEW obj, LPVOID ctx)
{
    auto d = (LPDIRECTINPUTDEVICE8W)ctx;
    DIPROPRANGE r = {};
    r.diph.dwSize = sizeof r;
    r.diph.dwHeaderSize = sizeof r.diph;
    r.diph.dwHow = DIPH_BYID;
    r.diph.dwObj = obj->dwType;
    r.lMin = -32768;
    r.lMax = 32767;
    d->SetProperty(DIPROP_RANGE, &r.diph);
    DIPROPDWORD dz = {};
    dz.diph.dwSize = sizeof dz;
    dz.diph.dwHeaderSize = sizeof dz.diph;
    dz.diph.dwHow = DIPH_BYID;
    dz.diph.dwObj = obj->dwType;
    dz.dwData = 0;
    d->SetProperty(DIPROP_DEADZONE, &dz.diph);
    return DIENUM_CONTINUE;
}

static BOOL CALLBACK EnumDevs(LPCDIDEVICEINSTANCEW inst, LPVOID)
{
    Dev dev;
    if (FAILED(g_di->CreateDevice(inst->guidInstance, &dev.d, nullptr))) return DIENUM_CONTINUE;
    wcsncpy_s(dev.name, inst->tszProductName, _TRUNCATE);
    dev.product = inst->guidProduct;
    { BYTE t = GET_DIDEVICE_TYPE(inst->dwDevType); dev.typ = t == DI8DEVTYPE_DRIVING ? 1 : t == DI8DEVTYPE_GAMEPAD ? 2 : 0; }
    if (FAILED(dev.d->SetDataFormat(&c_dfDIJoystick2))) { dev.d->Release(); return DIENUM_CONTINUE; }
    DIDEVCAPS caps = {};
    caps.dwSize = sizeof caps;
    dev.d->GetCapabilities(&caps);
    dev.ffb = (caps.dwFlags & DIDC_FORCEFEEDBACK) != 0;
    DIPROPGUIDANDPATH gp = {};
    gp.diph.dwSize = sizeof gp; gp.diph.dwHeaderSize = sizeof gp.diph; gp.diph.dwHow = DIPH_DEVICE;
    if (SUCCEEDED(dev.d->GetProperty(DIPROP_GUIDANDPATH, &gp.diph))) { _wcsupr_s(gp.wszPath); dev.xinput = wcsstr(gp.wszPath, L"IG_") != nullptr; }
    dev.d->EnumObjects(EnumAxes, dev.d, DIDFT_AXIS);
    g_devs.push_back(dev);
    return DIENUM_CONTINUE;
}

static void ReleaseEffects()
{
    if (g_const) { g_const->Stop(); g_const->Release(); g_const = nullptr; }
    if (g_damper) { g_damper->Stop(); g_damper->Release(); g_damper = nullptr; }
}

static bool CreateEffects(Dev& dev)
{
    DWORD axes[1] = { DIJOFS_X };
    LONG dir[1] = { 0 };

    DICONSTANTFORCE cf = { 0 };
    DIEFFECT e = {};
    e.dwSize = sizeof e;
    e.dwFlags = DIEFF_CARTESIAN | DIEFF_OBJECTOFFSETS;
    e.dwDuration = INFINITE;
    e.dwGain = DI_FFNOMINALMAX;
    e.dwTriggerButton = DIEB_NOTRIGGER;
    e.cAxes = 1;
    e.rgdwAxes = axes;
    e.rglDirection = dir;
    e.cbTypeSpecificParams = sizeof cf;
    e.lpvTypeSpecificParams = &cf;
    HRESULT hr = dev.d->CreateEffect(GUID_ConstantForce, &e, &g_const, nullptr);
    if (FAILED(hr)) { SetErr("CreateEffect ConstantForce", hr); g_const = nullptr; return false; }
    g_const->Start(1, 0);

    DICONDITION cond = {};
    cond.lPositiveCoefficient = 0;
    cond.lNegativeCoefficient = 0;
    cond.dwPositiveSaturation = DI_FFNOMINALMAX;
    cond.dwNegativeSaturation = DI_FFNOMINALMAX;
    e.cbTypeSpecificParams = sizeof cond;
    e.lpvTypeSpecificParams = &cond;
    hr = dev.d->CreateEffect(GUID_Damper, &e, &g_damper, nullptr);
    if (SUCCEEDED(hr)) g_damper->Start(1, 0); else g_damper = nullptr;   // Damper ist optional
    g_lastMag = 0x7fffffff;
    g_lastDamp = -1;
    return true;
}

static bool AcquireDev(int i)
{
    Dev& dev = g_devs[i];
    HRESULT hr = dev.d->Acquire();
    if (FAILED(hr)) return false;
    if (i == g_ffbDev)
    {
        // nach Neu-Erwerb (z. B. Fokuswechsel) Effekte wieder starten
        if (!g_const) CreateEffects(dev);
        else { g_const->Start(1, 0); if (g_damper) g_damper->Start(1, 0); }
    }
    return true;
}

API void FFB_Shutdown()
{
    ReleaseEffects();
    for (auto& d : g_devs)
    {
        if (d.d) { d.d->Unacquire(); d.d->Release(); }
    }
    g_devs.clear();
    g_ffbDev = -1;
    if (g_di) { g_di->Release(); g_di = nullptr; }
}

// Initialisiert DirectInput und sucht alle Controller. Liefert die Anzahl Geraete (oder -1 bei Fehler).
// preferName: Teil des Geraetenamens, der als FFB-Geraet bevorzugt wird (z. B. "MOZA"), darf leer sein.
API int FFB_Init(const wchar_t* preferName)
{
    FFB_Shutdown();
    g_err[0] = 0;
    HRESULT hr = DirectInput8Create(GetModuleHandleW(nullptr), DIRECTINPUT_VERSION, IID_IDirectInput8W, (void**)&g_di, nullptr);
    if (FAILED(hr)) { SetErr("DirectInput8Create", hr); return -1; }
    g_di->EnumDevices(DI8DEVCLASS_GAMECTRL, EnumDevs, nullptr, DIEDFL_ATTACHEDONLY);

    // FFB-Geraet waehlen: zuerst Namenstreffer, sonst erstes mit FFB
    for (int i = 0; i < (int)g_devs.size(); i++)
        if (g_devs[i].ffb && g_devs[i].typ != 2 && !g_devs[i].xinput && preferName && preferName[0])
        {
            wchar_t a[260], b[260];
            wcsncpy_s(a, g_devs[i].name, _TRUNCATE); _wcsupr_s(a);
            wcsncpy_s(b, preferName, _TRUNCATE); _wcsupr_s(b);
            if (wcsstr(a, b)) { g_ffbDev = i; break; }
        }
    if (g_ffbDev < 0)
        for (int i = 0; i < (int)g_devs.size(); i++)
            if (g_devs[i].ffb && g_devs[i].typ != 2 && !g_devs[i].xinput) { g_ffbDev = i; break; }

    g_hwnd = nullptr;
    EnumWindows(FindWnd, (LPARAM)&g_hwnd);

    for (int i = 0; i < (int)g_devs.size(); i++)
    {
        Dev& dev = g_devs[i];
        bool wantEx = (i == g_ffbDev) && g_hwnd;
        hr = dev.d->SetCooperativeLevel(g_hwnd ? g_hwnd : GetDesktopWindow(),
            (wantEx ? DISCL_EXCLUSIVE : DISCL_NONEXCLUSIVE) | DISCL_BACKGROUND);
        if (FAILED(hr) && wantEx)
        {
            SetErr("SetCooperativeLevel exklusiv", hr);
            wantEx = false;
            dev.d->SetCooperativeLevel(g_hwnd, DISCL_NONEXCLUSIVE | DISCL_BACKGROUND);
        }
        dev.exclusive = wantEx;
        if (i == g_ffbDev)
        {
            if (!wantEx) g_ffbDev = -1;   // FFB geht nur exklusiv (braucht ein Fenster)
            else
            {
                // eingebaute Zentrierfeder aus - die Kraft kommt komplett aus dem Spiel
                DIPROPDWORD ac = {};
                ac.diph.dwSize = sizeof ac;
                ac.diph.dwHeaderSize = sizeof ac.diph;
                ac.diph.dwHow = DIPH_DEVICE;
                ac.dwData = DIPROPAUTOCENTER_OFF;
                dev.d->SetProperty(DIPROP_AUTOCENTER, &ac.diph);
            }
        }
        AcquireDev(i);
    }
    return (int)g_devs.size();
}

API int FFB_DeviceCount() { return (int)g_devs.size(); }
API int FFB_FfbDevice() { return g_ffbDev; }
API const char* FFB_LastError() { return g_err; }

API int FFB_DeviceName(int i, wchar_t* buf, int len)
{
    if (i < 0 || i >= (int)g_devs.size() || !buf || len <= 0) return 0;
    wcsncpy_s(buf, len, g_devs[i].name, _TRUNCATE);
    return 1;
}

// Liest ein Geraet: 8 Achsen (-1..1: X, Y, Z, RX, RY, RZ, Slider0, Slider1), 128 Tasten (0/1), POV (Grad*100 oder -1)
API int FFB_Poll(int i, float* axes, unsigned char* buttons, int* pov)
{
    if (i < 0 || i >= (int)g_devs.size()) return 0;
    Dev& dev = g_devs[i];
    HRESULT hr = dev.d->Poll();
    if (FAILED(hr)) { AcquireDev(i); dev.d->Poll(); }
    hr = dev.d->GetDeviceState(sizeof dev.st, &dev.st);
    if (FAILED(hr))
    {
        if (!AcquireDev(i)) return 0;
        if (FAILED(dev.d->GetDeviceState(sizeof dev.st, &dev.st))) return 0;
    }
    const DIJOYSTATE2& s = dev.st;
    LONG raw[8] = { s.lX, s.lY, s.lZ, s.lRx, s.lRy, s.lRz, s.rglSlider[0], s.rglSlider[1] };
    if (axes) for (int k = 0; k < 8; k++) axes[k] = raw[k] >= 0 ? raw[k] / 32767.0f : raw[k] / 32768.0f;
    if (buttons) for (int k = 0; k < 128; k++) buttons[k] = (s.rgbButtons[k] & 0x80) ? 1 : 0;
    if (pov) *pov = (LOWORD(s.rgdwPOV[0]) == 0xFFFF) ? -1 : (int)s.rgdwPOV[0];
    return 1;
}

// Lenkmoment -1..1 (positiv = Rad will nach rechts drehen)
API void FFB_SetForce(float f)
{
    if (!g_const) return;
    if (f > 1) f = 1; if (f < -1) f = -1;
    LONG mag = (LONG)lroundf(f * DI_FFNOMINALMAX);
    if (mag == g_lastMag) return;
    g_lastMag = mag;
    DICONSTANTFORCE cf = { mag };
    DIEFFECT e = {};
    e.dwSize = sizeof e;
    e.dwFlags = DIEFF_CARTESIAN | DIEFF_OBJECTOFFSETS;
    e.cbTypeSpecificParams = sizeof cf;
    e.lpvTypeSpecificParams = &cf;
    HRESULT hr = g_const->SetParameters(&e, DIEP_TYPESPECIFICPARAMS);
    if (hr == DIERR_INPUTLOST || hr == DIERR_NOTEXCLUSIVEACQUIRED || hr == DIERR_NOTACQUIRED)
    {
        if (g_ffbDev >= 0 && AcquireDev(g_ffbDev)) g_const->SetParameters(&e, DIEP_TYPESPECIFICPARAMS | DIEP_START);
        g_lastMag = 0x7fffffff;
    }
}

// Daempfung 0..1
API void FFB_SetDamper(float c)
{
    if (!g_damper) return;
    if (c > 1) c = 1; if (c < 0) c = 0;
    LONG k = (LONG)lroundf(c * DI_FFNOMINALMAX);
    if (k == g_lastDamp) return;
    g_lastDamp = k;
    DICONDITION cond = {};
    cond.lPositiveCoefficient = k;
    cond.lNegativeCoefficient = k;
    cond.dwPositiveSaturation = DI_FFNOMINALMAX;
    cond.dwNegativeSaturation = DI_FFNOMINALMAX;
    DIEFFECT e = {};
    e.dwSize = sizeof e;
    e.dwFlags = DIEFF_CARTESIAN | DIEFF_OBJECTOFFSETS;
    e.cbTypeSpecificParams = sizeof cond;
    e.lpvTypeSpecificParams = &cond;
    g_damper->SetParameters(&e, DIEP_TYPESPECIFICPARAMS);
}

API void FFB_Stop()
{
    FFB_SetForce(0);
    FFB_SetDamper(0);
}

// Geraeteart (1 Lenkrad, 2 Gamepad, 0 sonstiges), Hersteller/Produkt (PID << 16 | VID), Force Feedback, XInput
API int FFB_DeviceInfo(int i, int* typ, unsigned int* vidpid, int* ffb, int* xinput)
{
    if (i < 0 || i >= (int)g_devs.size()) return 0;
    if (typ) *typ = g_devs[i].typ;
    if (vidpid) *vidpid = g_devs[i].product.Data1;
    if (ffb) *ffb = g_devs[i].ffb;
    if (xinput) *xinput = g_devs[i].xinput;
    return 1;
}

// Anzahl angeschlossener HID-Geraete: aendert sie sich, wurde etwas ein- oder ausgesteckt (schnell, ohne DirectInput)
API int FFB_HidCount()
{
    UINT n = 0;
    if (GetRawInputDeviceList(nullptr, &n, sizeof(RAWINPUTDEVICELIST)) == (UINT)-1 || n == 0) return 0;
    std::vector<RAWINPUTDEVICELIST> l(n + 8);
    n = (UINT)l.size();
    UINT g = GetRawInputDeviceList(l.data(), &n, sizeof(RAWINPUTDEVICELIST));
    if (g == (UINT)-1) return 0;
    int z = 0;
    for (UINT i = 0; i < g; i++) if (l[i].dwType == RIM_TYPEHID) z++;
    return z;
}
