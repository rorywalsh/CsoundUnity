; Cabbage2→3: horizontalSlider height set to 20px and centred vertically (16 widget(s))
<Cabbage>
{
    "widgets" : [
        { "type": "form", "caption": "Bow Draw & Release", "size": {"width": 456, "height": 532} },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 17, "width": 432, "height": 20},
            "label"   : {"text": "Draw creak level"},
            "channels": [
                {
                    "id"   : "drawCreakLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1.4, "defaultValue": 1.11, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "drawCreakLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 49, "width": 432, "height": 20},
            "label"   : {"text": "Draw tone level"},
            "channels": [
                {
                    "id"   : "drawToneLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 0.24, "defaultValue": 0.134, "skew": 1, "increment": 0.001}
                }
            ],
            "id"      : "drawToneLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 81, "width": 432, "height": 20},
            "label"   : {"text": "Draw start pitch (Hz)"},
            "channels": [
                {
                    "id"   : "drawBasePitch",
                    "event": "valueChanged",
                    "range": {"min": 70, "max": 280, "defaultValue": 95, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "drawBasePitch"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 113, "width": 432, "height": 20},
            "label"   : {"text": "Draw pitch rise (Hz)"},
            "channels": [
                {
                    "id"   : "drawPitchRise",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 500, "defaultValue": 203, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "drawPitchRise"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 145, "width": 432, "height": 20},
            "label"   : {"text": "Draw tone brightness"},
            "channels": [
                {
                    "id"   : "drawBrightness",
                    "event": "valueChanged",
                    "range": {"min": 0.25, "max": 2, "defaultValue": 1.84, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "drawBrightness"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 187, "width": 432, "height": 20},
            "label"   : {"text": "Release level"},
            "channels": [
                {
                    "id"   : "releaseLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 0.9, "defaultValue": 0.7, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "releaseLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 219, "width": 432, "height": 20},
            "label"   : {"text": "Release string pitch (Hz)"},
            "channels": [
                {
                    "id"   : "releasePitch",
                    "event": "valueChanged",
                    "range": {"min": 100, "max": 350, "defaultValue": 182, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "releasePitch"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 251, "width": 432, "height": 20},
            "label"   : {"text": "Release ring decay (ms)"},
            "channels": [
                {
                    "id"   : "releaseDecayMs",
                    "event": "valueChanged",
                    "range": {"min": 25, "max": 260, "defaultValue": 125, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "releaseDecayMs"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 283, "width": 432, "height": 20},
            "label"   : {"text": "Release click level"},
            "channels": [
                {
                    "id"   : "releaseClick",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 0.8, "defaultValue": 0.52, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "releaseClick"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 323, "width": 432, "height": 20},
            "label"   : {"text": "Arrow flight level"},
            "channels": [
                {
                    "id"   : "flightLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1.8, "defaultValue": 1.13, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "flightLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 351, "width": 432, "height": 20},
            "label"   : {"text": "Arrow low-pass (Hz)"},
            "channels": [
                {
                    "id"   : "flightCutoff",
                    "event": "valueChanged",
                    "range": {"min": 140, "max": 1800, "defaultValue": 1037, "skew": 0.6, "increment": 1}
                }
            ],
            "id"      : "flightCutoff"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 379, "width": 432, "height": 20},
            "label"   : {"text": "Arrow duration (x)"},
            "channels": [
                {
                    "id"   : "flightDuration",
                    "event": "valueChanged",
                    "range": {"min": 0.25, "max": 2, "defaultValue": 0.7, "skew": 1, "increment": 0.05}
                }
            ],
            "id"      : "flightDuration"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 407, "width": 432, "height": 20},
            "label"   : {"text": "Arrow fade strength"},
            "channels": [
                {
                    "id"   : "flightFade",
                    "event": "valueChanged",
                    "range": {"min": 1.4, "max": 8, "defaultValue": 3.4, "skew": 1, "increment": 0.1}
                }
            ],
            "id"      : "flightFade"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 435, "width": 432, "height": 20},
            "label"   : {"text": "Arrow Doppler drop (semitones)"},
            "channels": [
                {
                    "id"   : "flightDoppler",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 16, "defaultValue": 12, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "flightDoppler"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 463, "width": 432, "height": 20},
            "label"   : {"text": "Arrow Doppler start (%)"},
            "channels": [
                {
                    "id"   : "flightDopplerStart",
                    "event": "valueChanged",
                    "range": {"min": 1, "max": 30, "defaultValue": 4.5, "skew": 1, "increment": 0.5}
                }
            ],
            "id"      : "flightDopplerStart"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 491, "width": 432, "height": 20},
            "label"   : {"text": "Arrow Doppler sweep (%)"},
            "channels": [
                {
                    "id"   : "flightDopplerSweep",
                    "event": "valueChanged",
                    "range": {"min": 5, "max": 65, "defaultValue": 46, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "flightDopplerSweep"
        }
    ],
    "pluginId": "BwDr"
}

</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT

ksmps = 32
nchnls = 2
0dbfs = 1

#include "../Shared/UDOs/Elements/Air.udo"
#include "../Shared/UDOs/Core/SoftLimit.udo"

seed 0
maxalloc 2, 4
gaL init 0
gaR init 0

instr 1
    kPull portk limit(chnget:k("tension"), 0, 1), 0.035
    kMotion portk limit(chnget:k("movement"), 0, 1), 0.045
    kCreakLevel portk limit(chnget:k("drawCreakLevel"), 0, 1.4), 0.03, 1.11
    kToneLevel portk limit(chnget:k("drawToneLevel"), 0, 0.24), 0.03, 0.134
    kBasePitch portk limit(chnget:k("drawBasePitch"), 70, 280), 0.03, 95
    kPitchRise portk limit(chnget:k("drawPitchRise"), 0, 500), 0.03, 203
    kBrightness portk limit(chnget:k("drawBrightness"), 0.25, 2), 0.03, 1.84

    kIrregular randomi 0.64, 1.36, 12
    aPhase phasor (8 + 16 * kPull) * kIrregular
    aPulse = 19 * aPhase * (1 - aPhase) ^ 7
    aNoise noise 1, 0
    aGrain = aNoise * aPulse
    aLimb mode aGrain, 142, 4.8
    aGrip mode aGrain, 368, 6.2
    aRub butterbp aGrain, 790 + 460 * kPull, 730
    aCreakGain interp kCreakLevel * kMotion * (0.038 + 0.17 * kPull ^ 1.65)
    aCreak = (0.37 * aLimb + 0.57 * aGrip + 0.21 * aRub) * aCreakGain

    kWaver rspline 0.975, 1.025, 5, 11
    kStringPitch = (kBasePitch + kPitchRise * kPull ^ 1.35) * kWaver
    aFundamental poscil 1, kStringPitch
    aOvertone poscil 0.34, 2 * kStringPitch
    aTension butterlp aFundamental + aOvertone, min(kBrightness * (315 + 1080 * kPull ^ 2), sr * 0.4)
    aTensionGain interp kToneLevel * kMotion * kPull ^ 1.2
    aDraw = aCreak + aTension * aTensionGain * (0.7 + 0.3 * aPulse)
    gaL += aDraw
    gaR += aDraw
endin

instr 2
    iPull limit p4, 0, 1
    iReleaseLevel limit chnget:i("releaseLevel"), 0, 0.9
    iReleasePitch limit chnget:i("releasePitch"), 100, 350
    iReleaseDecay = limit(chnget:i("releaseDecayMs"), 25, 260) * 0.001
    iReflection = 0.87 ^ (0.115 / iReleaseDecay)
    iReleaseClick limit chnget:i("releaseClick"), 0, 0.8
    iFlightLevel limit chnget:i("flightLevel"), 0, 1.8
    iFlightCutoff limit chnget:i("flightCutoff"), 140, 1800
    iFlightDuration = p3 * limit(chnget:i("flightDuration"), 0.25, 2)
    iFlightFade limit chnget:i("flightFade"), 1.4, 8
    iDopplerDrop limit chnget:i("flightDoppler"), 0, 16
    iDopplerStart = iFlightDuration * limit(chnget:i("flightDopplerStart"), 1, 30) * 0.01
    iDopplerSweep = iFlightDuration * limit(chnget:i("flightDopplerSweep"), 5, 65) * 0.01
    p3 = max(max(p3, iFlightDuration), 0.028 + iReleaseDecay + 0.048)
    aNoise noise 1, 0
    aContact linseg 0, 0.0007, 1, 0.0032, 0.19, 0.0045, 0
    aStrike = aNoise * aContact
    aClick butterbp aStrike, 3200 + 520 * iPull, 3900
    aString repluck 0, 0.62, iReleasePitch, 0.21, iReflection, aStrike * 0.55
    aString butterhp aString, 110
    aLimb mode aStrike, 136, 4
    aFrame mode aStrike, 388, 6.4
    aRing linseg 1, 0.028, 1, iReleaseDecay, 0.015, 0.048, 0
    iStrength = sqrt(iPull)
    aRelease = iReleaseLevel * iStrength * (0.36 * aString * aRing + 0.30 * aLimb + 0.17 * aFrame + iReleaseClick * aClick)

    ; The arrow shares the release noise, so one stream excites both the string and the flight.
    iFlightAmp = iFlightLevel * (0.30 + 0.50 * iPull) * iStrength
    aFlightL, aFlightR AirDeparture aNoise, iFlightDuration, 0.065, iFlightCutoff, 145 / 420, iFlightFade, iDopplerDrop, iDopplerStart, iDopplerSweep, iFlightAmp, 0.55, 0.93, p3
    gaL += aRelease + aFlightL
    gaR += aRelease + aFlightR
endin

instr 99
    out Saturate(gaL, 0.9), Saturate(gaR, 0.9)
    clear gaL, gaR
endin
</CsInstruments>
<CsScore>
f 0 z
i 1 0 z
i 99 0 z
</CsScore>
</CsoundSynthesizer>
