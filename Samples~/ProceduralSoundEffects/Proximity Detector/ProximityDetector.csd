<Cabbage>
{
    "widgets" : [
        { "type": "form", "caption": "Proximity Detector", "size": {"width": 480, "height": 400} },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 17, "width": 456, "height": 20},
            "label"   : {"text": "Near rate (Hz)"},
            "channels": [
                {
                    "id"   : "rateNear",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 90, "defaultValue": 26, "skew": 1, "increment": 0.1}
                }
            ],
            "id"      : "rateNear"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 49, "width": 456, "height": 20},
            "label"   : {"text": "Far rate (Hz)"},
            "channels": [
                {
                    "id"   : "rateFar",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 90, "defaultValue": 1, "skew": 1, "increment": 0.1}
                }
            ],
            "id"      : "rateFar"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 81, "width": 456, "height": 20},
            "label"   : {"text": "Rate curve"},
            "channels": [
                {
                    "id"   : "rateCurve",
                    "event": "valueChanged",
                    "range": {"min": 0.5, "max": 3, "defaultValue": 1.4, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "rateCurve"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 113, "width": 456, "height": 20},
            "label"   : {"text": "Timing jitter"},
            "channels": [
                {
                    "id"   : "jitter",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 1, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "jitter"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 145, "width": 456, "height": 20},
            "label"   : {"text": "Click tone (Hz)"},
            "channels": [
                {
                    "id"   : "clickTone",
                    "event": "valueChanged",
                    "range": {"min": 300, "max": 5000, "defaultValue": 2400, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "clickTone"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 177, "width": 456, "height": 20},
            "label"   : {"text": "Tail / interval"},
            "channels": [
                {
                    "id"   : "tailRatio",
                    "event": "valueChanged",
                    "range": {"min": 0.001, "max": 2, "defaultValue": 0.005, "skew": 1, "increment": 0.001}
                }
            ],
            "id"      : "tailRatio"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 209, "width": 456, "height": 20},
            "label"   : {"text": "Click detune (cents)"},
            "channels": [
                {
                    "id"   : "clickSpread",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 60, "defaultValue": 45, "skew": 1, "increment": 1}
                }
            ],
            "id"      : "clickSpread"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 241, "width": 456, "height": 20},
            "label"   : {"text": "Click level"},
            "channels": [
                {
                    "id"   : "clickLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.65, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "clickLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 305, "width": 456, "height": 20},
            "label"   : {"text": "Detection range"},
            "channels": [
                {
                    "id"   : "detectRange",
                    "event": "valueChanged",
                    "range": {"min": 0.05, "max": 1, "defaultValue": 0.98, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "detectRange"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 337, "width": 456, "height": 20},
            "label"   : {"text": "Output level"},
            "channels": [
                {
                    "id"   : "outputLevel",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 1, "defaultValue": 0.8, "skew": 1, "increment": 0.01}
                }
            ],
            "id"      : "outputLevel"
        },
        {
            "type"    : "horizontalSlider",
            "bounds"  : {"left": 12, "top": 369, "width": 456, "height": 20},
            "label"   : {"text": "Output gain (dB)"},
            "channels": [
                {
                    "id"   : "outputGainDb",
                    "event": "valueChanged",
                    "range": {"min": 0, "max": 12, "defaultValue": 0, "skew": 1, "increment": 0.1}
                }
            ],
            "id"      : "outputGainDb"
        }
    ],
    "pluginId": "PrxD"
}
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d -m0
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT

ksmps = 32
nchnls = 2
0dbfs = 1

#include "../Shared/UDOs/Core/Modal.udo"
#include "../Shared/UDOs/Core/SoftLimit.udo"

seed 0
gkDistance chnexport "distance", 1
gkDistance init 1
gaDry init 0
maxalloc 2, 16

; Map distance to a click clock. Each tick starts one resonator voice.
instr 1
    kRawDistance limit gkDistance, 0, 1
    kDistance portk kRawDistance, 0.025, 1
    kRange limit chnget:k("detectRange"), 0.05, 1
    kNear limit chnget:k("rateNear"), 0, 90
    kFar limit chnget:k("rateFar"), 0, kNear
    kCurve limit chnget:k("rateCurve"), 0.5, 3
    ; Normalize within the detection range so the curve spans far rate to near rate.
    kProximity = 1 - limit(kDistance / kRange, 0, 1)
    kRate = kFar + (kNear - kFar) * kProximity ^ kCurve
    ; Hold a random rate multiplier for one nominal period. At zero jitter the clock is regular.
    kJitter limit chnget:k("jitter"), 0, 1
    kWobble randomh -1, 1, kRate
    ; Use raw distance at the boundary so clicks stop immediately while existing tails decay.
    kActive = (kRawDistance < 1 && kRawDistance <= kRange && kRate > 0 ? 1 : 0)
    kTrigger metro kActive * kRate * (1 + 0.9 * kJitter * kWobble)
    if kActive == 1 && kTrigger == 1 then
        ; Shorten tails as ticks get closer together. Ratios above one allow deliberate overlap.
        kRatio limit chnget:k("tailRatio"), 0.001, 2
        kTail limit kRatio / kRate, 0.001, 0.26
        kTone limit chnget:k("clickTone"), 300, 5000
        kSpread limit chnget:k("clickSpread"), 0, 60
        kLevel limit chnget:k("clickLevel"), 0, 1
        ; Allow a block for event scheduling before rounding the audible tail to whole blocks.
        kDuration = (1 + ceil(kTail * kr)) / kr
        schedulek 2, 0, kDuration, kTone, kSpread, kLevel, kTail
    endif
endin

; Each voice captures its pitch, level and tail length at the trigger.
instr 2
    iDetune random -p5, p5
    iFrequency = p4 * cent(iDetune)
    aClick = ModePing(iFrequency, p7, p6)
    gaDry += aClick
endin

; Mix the shared click bus, then apply the final gain and output level.
instr 99
    kOutput portk limit(chnget:k("outputLevel"), 0, 1), 0.02
    aOutput interp kOutput
    kGainDb portk limit(chnget:k("outputGainDb"), 0, 12), 0.02
    aGain interp ampdb(kGainDb)
    ; Boost the mix before the saturation, so loud peaks bend there and not later.
    aMix = Saturate(gaDry * aGain, 0.85) * aOutput
    out aMix, aMix
    clear gaDry
endin
</CsInstruments>
<CsScore>
i 1 0 z
i 99 0 z
</CsScore>
</CsoundSynthesizer>
