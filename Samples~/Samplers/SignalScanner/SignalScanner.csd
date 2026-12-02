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
    kTuning limit chnget:k("tuning"), 0, 1
    kAlignment limit chnget:k("alignment"), 0, 1
    kTuning portk kTuning, 0.035
    kAlignment portk kAlignment, 0.04
    kReception = kTuning * kAlignment

    aVoice inch 1
    aVoice butterhp aVoice, 650 - 420 * kReception
    aVoice butterlp aVoice, 800 + 3100 * kReception
    kVoice portk kReception ^ 2.2, 0.02
    aVoiceGain interp kVoice

    aNoise rand 1
    aStatic butterhp aNoise, 550
    aStatic butterlp aStatic, 6000
    aStaticGain interp 0.016 + 0.10 * (1 - kReception)

    ; The pilot gets stronger as the antenna points toward the transmitter.
    ; A mistuned receiver also makes the pilot higher and rougher.
    aPulse phasor 1.8
    aEnvelope = 34 * aPulse * (1 - aPulse) ^ 12
    aPilot oscili 1, 520 + 920 * (1 - kTuning)
    kPilotFade limit (0.75 - kReception) / 0.75, 0, 1
    aPilotGain interp (0.008 + 0.085 * kAlignment) * kPilotFade
    aInterference oscili 1, 34 + 70 * (1 - kTuning)
    aPilot = aPilot * aEnvelope * aPilotGain * (1 + 0.7 * aInterference * (1 - kTuning))

    aRadio = 0.8 * aVoice * aVoiceGain + aStatic * aStaticGain + aPilot
    aOut = 0.9 * tanh(aRadio)
    out aOut, aOut
endin
</CsInstruments>
<CsScore>
f 0 z
i 1 0 z
</CsScore>
</CsoundSynthesizer>
