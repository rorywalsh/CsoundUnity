<Cabbage>
form caption("Bow Draw & Release") size(456, 532) pluginId("BwDr")
hslider bounds(12, 12, 432, 30) channel("drawCreakLevel") text("Draw creak level") range(0, 1.4, 1.11, 1, 0.01)
hslider bounds(12, 44, 432, 30) channel("drawToneLevel") text("Draw tone level") range(0, 0.24, 0.134, 1, 0.001)
hslider bounds(12, 76, 432, 30) channel("drawBasePitch") text("Draw start pitch (Hz)") range(70, 280, 95, 1, 1)
hslider bounds(12, 108, 432, 30) channel("drawPitchRise") text("Draw pitch rise (Hz)") range(0, 500, 203, 1, 1)
hslider bounds(12, 140, 432, 30) channel("drawBrightness") text("Draw tone brightness") range(0.25, 2, 1.84, 1, 0.01)
hslider bounds(12, 182, 432, 30) channel("releaseLevel") text("Release level") range(0, 0.9, 0.7, 1, 0.01)
hslider bounds(12, 214, 432, 30) channel("releasePitch") text("Release string pitch (Hz)") range(100, 350, 182, 1, 1)
hslider bounds(12, 246, 432, 30) channel("releaseDecayMs") text("Release ring decay (ms)") range(25, 260, 125, 1, 1)
hslider bounds(12, 278, 432, 30) channel("releaseClick") text("Release click level") range(0, 0.8, 0.52, 1, 0.01)
hslider bounds(12, 320, 432, 26) channel("flightLevel") text("Arrow flight level") range(0, 1.8, 1.13, 1, 0.01)
hslider bounds(12, 348, 432, 26) channel("flightCutoff") text("Arrow low-pass (Hz)") range(140, 1800, 1037, 0.6, 1)
hslider bounds(12, 376, 432, 26) channel("flightDuration") text("Arrow duration (x)") range(0.25, 2, 0.7, 1, 0.05)
hslider bounds(12, 404, 432, 26) channel("flightFade") text("Arrow fade strength") range(1.4, 8, 3.4, 1, 0.1)
hslider bounds(12, 432, 432, 26) channel("flightDoppler") text("Arrow Doppler drop (semitones)") range(0, 16, 12, 1, 1)
hslider bounds(12, 460, 432, 26) channel("flightDopplerStart") text("Arrow Doppler start (%)") range(1, 30, 4.5, 1, 0.5)
hslider bounds(12, 488, 432, 26) channel("flightDopplerSweep") text("Arrow Doppler sweep (%)") range(5, 65, 46, 1, 1)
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

    aFlightPhase line 0, iFlightDuration, 1
    aFlightAttack limit aFlightPhase / 0.065, 0, 1
    aFlightDistance limit 1 - aFlightPhase, 0, 1
    aFlightGain = aFlightAttack * aFlightDistance ^ iFlightFade
    iDistanceEnd = iFlightCutoff * (145 / 420)
    kDistanceCutoff expseg iFlightCutoff, iFlightDuration, iDistanceEnd, p3, iDistanceEnd
    kDopplerSemis linseg 0, iDopplerStart, 0, iDopplerSweep, -iDopplerDrop
    kDoppler = semitone(kDopplerSemis)
    kFlightCutoff = limit(kDistanceCutoff * kDoppler, 30, sr * 0.4)
    aFlight butterhp aNoise, 60
    aFlight butterlp aFlight, kFlightCutoff
    aFlight butterlp aFlight, kFlightCutoff
    kFlightCenter = limit(0.63 * kFlightCutoff, 20, sr * 0.4)
    aFlightFocus butterbp aFlight, kFlightCenter, 0.7 * kFlightCenter
    aFlight += aFlightFocus * (iDopplerDrop / 12)
    kFlightPan linseg 0.55, iFlightDuration, 0.93
    aFlightL, aFlightR pan2 aFlight * aFlightGain * iFlightLevel * (0.30 + 0.50 * iPull) * iStrength, kFlightPan
    gaL += aRelease + aFlightL
    gaR += aRelease + aFlightR
endin

instr 99
    out 0.9 * tanh(gaL), 0.9 * tanh(gaR)
    clear gaL, gaR
endin
</CsInstruments>
<CsScore>
f 0 z
i 1 0 z
i 99 0 z
</CsScore>
</CsoundSynthesizer>
