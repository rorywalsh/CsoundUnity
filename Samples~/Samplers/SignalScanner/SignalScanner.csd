<Cabbage>
form caption("Signal Scanner") size(456, 408) pluginId("RaSc")
combobox bounds(12, 12, 210, 26) channel("noiseColor") caption("Noise colour") items("White", "Pink", "Brown") value(2)
combobox bounds(234, 12, 210, 26) channel("dropoutStyle") caption("Dropout") items("Packet Repeat", "Flutter", "Squelch", "Mute") value(1)
hslider bounds(12, 46, 432, 30) channel("noiseLevel") text("Noise") range(0, 0.4, 0.12, 1, 0.001)
hslider bounds(12, 78, 432, 30) channel("dropoutAmount") text("Dropout chance") range(0, 1, 0.9, 1, 0.01)
hslider bounds(12, 110, 432, 30) channel("dropoutMs") text("Dropout length (ms)") range(50, 450, 300, 1, 1)
hslider bounds(12, 142, 432, 30) channel("grainMs") text("Grain length (ms)") range(25, 130, 68, 1, 1)
hslider bounds(12, 174, 432, 30) channel("lowCut") text("Low cut (Hz)") range(60, 1100, 100, 1, 1)
hslider bounds(12, 206, 432, 30) channel("highCut") text("High cut (Hz)") range(1100, 9000, 7400, 1, 1)
hslider bounds(12, 238, 432, 30) channel("drive") text("Drive") range(0, 1, 0.05, 1, 0.01)
hslider bounds(12, 270, 432, 30) channel("crackle") text("Crackle") range(0, 1, 0, 1, 0.01)
hslider bounds(12, 318, 432, 30) channel("tuning") text("Tuning") range(0, 1, 0, 1, 0.001)
hslider bounds(12, 350, 432, 30) channel("alignment") text("Alignment") range(0, 1, 0, 1, 0.001)
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT

ksmps = 32
nchnls = 2
nchnls_i = 2
0dbfs = 1

instr 1
    kTuning portk limit(chnget:k("tuning"), 0, 1), 0.035
    kAlignment portk limit(chnget:k("alignment"), 0, 1), 0.04
    kReception = kTuning * kAlignment
    kLoss = limit((0.9 - kReception) / 0.9, 0, 1)

    kChance limit chnget:k("dropoutAmount"), 0, 1
    kLength = limit(chnget:k("dropoutMs"), 50, 450) * 0.001
    kNow timeinsts
    kStart init 0
    kEnd init 0
    kTick metro 1.6 + 3.8 * kLoss
    kDraw random 0, 1
    kLengthVariance random 0.6, 1
    if kTick == 1 && kNow >= kEnd + 0.065 && kDraw < kChance * sqrt(kLoss) then
        kStart = kNow
        kEnd = kNow + kLength * kLengthVariance
    endif
    kDrop = (kNow < kEnd ? 1 : 0)
    kDropBlend portk kDrop, 0.007

    ; During a dropout, the increasing delay holds the read position in the captured speech.
    ; Half-grain offsets and complementary Hann windows hide each head wrapping.
    kGrain portk limit(chnget:k("grainMs"), 25, 130) * 0.001, 0.045, 0.068
    aPhase phasor 1 / kGrain
    aPhaseB wrap aPhase + 0.5, 0, 1
    aWindow = 0.5 - 0.5 * cos(aPhase * 2 * $M_PI)
    aAge interp limit(kNow - kStart, 0, 0.56)
    aOffset = 0.165 + aAge
    aInput inch 1
    aBuffer delayr 0.8
    aLive deltap3 0.026
    aGrainA deltap3 aOffset - aPhase * kGrain
    aGrainB deltap3 aOffset - aPhaseB * kGrain
    delayw aInput
    aRepeat = aGrainA * aWindow + aGrainB * (1 - aWindow)

    kStyle limit chnget:k("dropoutStyle"), 1, 4
    kPacket portk (kStyle == 1 ? 1 : 0), 0.015
    kFlutter portk (kStyle == 2 ? 1 : 0), 0.015
    kSquelch portk (kStyle == 3 ? 1 : 0), 0.015
    kFlutterOsc oscili 1, 5 + 6 * kLoss
    kMute = kDropBlend * (1 - kFlutter * (0.62 + 0.20 * kFlutterOsc))
    kSquelchBurst portk kSquelch * (kNow >= kEnd && kNow < kEnd + 0.055 && kEnd > 0 ? 1 : 0), 0.004
    aLiveGain interp 1 - kMute
    aRepeatGain interp kDropBlend * kPacket
    aVoice = aLive * aLiveGain + aRepeat * aRepeatGain

    kLow portk limit(chnget:k("lowCut"), 60, 1100) + 360 * kLoss, 0.04
    kHigh portk limit(chnget:k("highCut"), 1100, sr * 0.43), 0.04
    aVoice butterhp aVoice, kLow
    aVoice butterlp aVoice, max(kLow + 100, kHigh * (1 - 0.70 * kLoss))
    kDrive portk limit(chnget:k("drive"), 0, 1), 0.025
    aVoice = tanh(aVoice * (1 + 6 * kDrive)) / (1 + 2.7 * kDrive)
    aVoiceGain interp 0.87 * kReception ^ 1.35

    aWhite rand 1
    aPink pinkish aWhite, 1
    aBrown tone aWhite, 115
    aBrown butterhp aBrown, 45
    kNoiseColor limit chnget:k("noiseColor"), 1, 3
    kPinkMix portk (kNoiseColor == 2 ? 1 : 0), 0.023
    kBrownMix portk (kNoiseColor == 3 ? 1 : 0), 0.023
    aNoise = aWhite * (1 - kPinkMix - kBrownMix) + aPink * kPinkMix + aBrown * kBrownMix * 3.2
    aNoise butterlp aNoise, min(sr * 0.42, 2200 + kHigh * 0.65)
    kNoiseLevel portk limit(chnget:k("noiseLevel"), 0, 0.4), 0.03
    aNoiseGain interp kNoiseLevel * (0.105 + 0.66 * kLoss + 0.21 * kSquelch * kDropBlend)
    kCrackle portk limit(chnget:k("crackle"), 0, 1), 0.026
    aCrackle dust2 0.6 * kCrackle, 2 + 95 * kCrackle
    aCrackle butterbp aCrackle, 1800, 2200
    aBurst butterbp aWhite, 2400, 2500
    aRadio = aVoice * aVoiceGain + aNoise * aNoiseGain + 0.8 * aCrackle + 0.22 * aBurst * kSquelchBurst
    aOut = 0.9 * tanh(aRadio)
    out aOut, aOut
endin
</CsInstruments>
<CsScore>
f 0 z
i 1 0 z
</CsScore>
</CsoundSynthesizer>
