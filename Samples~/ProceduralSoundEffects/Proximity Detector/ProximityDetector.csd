<Cabbage>
form caption("Proximity Detector") size(480, 400), pluginId("PrxD")
hslider bounds(12, 12, 456, 30) channel("rateNear") text("Near rate (Hz)") range(0, 90, 26, 1, 0.1)
hslider bounds(12, 44, 456, 30) channel("rateFar") text("Far rate (Hz)") range(0, 90, 1, 1, 0.1)
hslider bounds(12, 76, 456, 30) channel("rateCurve") text("Rate curve") range(0.5, 3, 1.4, 1, 0.01)
hslider bounds(12, 108, 456, 30) channel("jitter") text("Timing jitter") range(0, 1, 1, 1, 0.01)
hslider bounds(12, 140, 456, 30) channel("clickTone") text("Click tone (Hz)") range(300, 5000, 2400, 1, 1)
hslider bounds(12, 172, 456, 30) channel("tailRatio") text("Tail / interval") range(0.001, 2, 0.005, 1, 0.001)
hslider bounds(12, 204, 456, 30) channel("clickSpread") text("Click detune (cents)") range(0, 60, 45, 1, 1)
hslider bounds(12, 236, 456, 30) channel("clickLevel") text("Click level") range(0, 1, 0.65, 1, 0.01)
hslider bounds(12, 268, 456, 30) channel("space") text("Room send") range(0, 1, 0.03, 1, 0.01)
hslider bounds(12, 300, 456, 30) channel("detectRange") text("Detection range") range(0.05, 1, 0.98, 1, 0.01)
hslider bounds(12, 332, 456, 30) channel("outputLevel") text("Output level") range(0, 1, 0.8, 1, 0.01)
hslider bounds(12, 364, 456, 30) channel("outputGainDb") text("Output gain (dB)") range(0, 12, 0, 1, 0.1)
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

seed 0
gkDistance chnexport "distance", 1
gkDistance init 1
gaDry init 0
gaSend init 0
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
        kSpace limit chnget:k("space"), 0, 1
        ; Allow a block for event scheduling before rounding the audible tail to whole blocks.
        kDuration = (1 + ceil(kTail * kr)) / kr
        schedkwhen kTrigger, 0, 0, 2, 0, kDuration, kTone, kSpread, kLevel, kSpace, kTail
    endif
endin

; Each voice captures its pitch, level, room send and tail length at the trigger.
instr 2
    iDetune random -p5, p5
    iFrequency = p4 * cent(iDetune)
    ; A mode resonance drops 40 dB in about 1.466 * Q / frequency seconds.
    iQ = max(1, p8 * iFrequency / 1.466)
    ; A one-sample impulse keeps the excitation spectrum independent of ksmps.
    aImpulse mpulse 1, 0
    aRing mode aImpulse, iFrequency, iQ
    ; Fade the last part of the resonance so the voice ends without a discontinuity.
    aEnd linseg 1, p8 * 0.8, 1, p8 * 0.2, 0
    aClick = aRing * aEnd * p6
    gaDry += aClick
    gaSend += aClick * p7
endin

; Mix the shared click and room buses, then apply the final gain and output level.
instr 99
    kOutput portk limit(chnget:k("outputLevel"), 0, 1), 0.02
    aOutput interp kOutput
    kGainDb portk limit(chnget:k("outputGainDb"), 0, 12), 0.02
    aGain interp ampdb(kGainDb)
    aRoomL, aRoomR reverbsc gaSend, gaSend, 0.76, min(6000, sr * 0.4)
    ; Boost the complete stereo mix before the soft ceiling to keep peaks bounded.
    out 0.85 * tanh((gaDry + aRoomL) * aGain) * aOutput, 0.85 * tanh((gaDry + aRoomR) * aGain) * aOutput
    clear gaDry, gaSend
endin
</CsInstruments>
<CsScore>
i 1 0 z
i 99 0 z
</CsScore>
</CsoundSynthesizer>
