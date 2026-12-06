<Cabbage>
form caption("Energy Charge") size(480, 912) pluginId("EnCh")
hslider bounds(12, 12, 456, 30) channel("outputLevel") text("Output level") range(0, 1, 0.72, 1, 0.01)
hslider bounds(12, 44, 456, 30) channel("chargeLevel") text("Oscillator 1 level") range(0, 1, 0.56, 1, 0.01)
hslider bounds(12, 76, 456, 30) channel("chargePitch") text("Coil fundamental (Hz)") range(35, 180, 62, 1, 1)
hslider bounds(12, 108, 456, 30) channel("chargeRise") text("Coil pitch rise (octaves)") range(0, 3.5, 2.2, 1, 0.05)
hslider bounds(12, 140, 456, 30) channel("chargeCurvePower") text("Charge curve power") range(-2, 4, 1, 1, 0.01)
hslider bounds(12, 172, 456, 30) channel("chargeDrive") text("Filter sweep") range(0, 1, 0.54, 1, 0.01)
hslider bounds(12, 204, 456, 30) channel("coilResonance") text("Coil resonance") range(0, 0.9, 0.7, 1, 0.01)
hslider bounds(12, 236, 456, 30) channel("coilPulseWidth") text("Coil pulse width (%)") range(10, 50, 28, 1, 1)
hslider bounds(12, 268, 456, 30) channel("coil2Level") text("Oscillator 2 level") range(0, 1, 0.28, 1, 0.01)
hslider bounds(12, 300, 456, 30) channel("coil2Detune") text("Oscillator 2 detune (Hz)") range(-20, 20, 3.5, 1, 0.1)
hslider bounds(12, 332, 456, 30) channel("coilJitter") text("Coil jitter (cents)") range(0, 100, 30, 1, 1)
hslider bounds(12, 364, 456, 30) channel("coilJitterRate") text("Jitter rate (Hz)") range(0.1, 12, 3.5, 1, 0.1)
hslider bounds(12, 396, 456, 30) channel("fullPitchDepth") text("Full charge pitch depth (cents)") range(0, 50, 0, 1, 0.1)
hslider bounds(12, 428, 456, 30) channel("fullPitchRate") text("Full charge pitch rate (Hz)") range(0.2, 8, 0.7, 1, 0.01)
hslider bounds(12, 460, 456, 30) channel("holdRipple") text("Stored charge ripple") range(0, 1, 0.36, 1, 0.01)
hslider bounds(12, 492, 456, 30) channel("humLevel") text("Mains hum level") range(0, 1, 0.45, 1, 0.01)
hslider bounds(12, 524, 456, 30) channel("humPitch") text("Mains frequency (Hz)") range(50, 60, 50, 1, 10)
hslider bounds(12, 556, 456, 30) channel("sparkLevel") text("Spark level") range(0, 1, 0.41, 1, 0.01)
hslider bounds(12, 588, 456, 30) channel("sparkRate") text("Spark rate (Hz)") range(0, 80, 31, 1, 1)
hslider bounds(12, 620, 456, 30) channel("sparkTone") text("Spark tone") range(0, 1, 0.45, 1, 0.01)
combobox bounds(12, 652, 456, 30) channel("sparkTrigger") caption("Spark trigger") items("Random (dust)", "Mains synced") value(2)
hslider bounds(12, 684, 456, 30) channel("dischargeLevel") text("Discharge level") range(0, 1, 0.70, 1, 0.01)
hslider bounds(12, 716, 456, 30) channel("dischargeMs") text("Discharge length (ms)") range(80, 1000, 540, 1, 5)
hslider bounds(12, 748, 456, 30) channel("dischargePitch") text("Discharge pitch offset (semitones)") range(-24, 24, 0, 1, 1)
hslider bounds(12, 780, 456, 30) channel("dischargeSnap") text("Discharge snap") range(0, 1, 0.58, 1, 0.01)
hslider bounds(12, 812, 456, 30) channel("coilWave") text("Coil waveform (triangle to pulse)") range(0, 1, 0, 1, 0.01)
hslider bounds(12, 844, 456, 30) channel("coilSaturation") text("Coil saturation") range(0, 4, 0.65, 1, 0.01)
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

; Use a clock seed so a fresh performance gets different spark and drift sequences.
seed 0

; Each spark has 60 ms to ring. The voice cap bounds the cost of dense bursts.
giArcVoices = 24
giArcSeconds = 0.06
gaLeft init 0
gaRight init 0
gaRoomLeft init 0
gaRoomRight init 0
; The discharge reads this memory even after Unity resets the charge.
gkStoredPitch init 62
; Bound overlapping discharges and sparks so dense bursts have a fixed voice budget.
maxalloc 2, 4
maxalloc 3, giArcVoices

gkChargeLevel init 0.56
gkChargePitch init 62
gkChargeRise init 2.2
gkChargeCurvePower init 1
gkChargeDrive init 0.54
gkCoilResonance init 0.7
gkCoilWave init 0
gkCoilSaturation init 0.65
gkCoilPulseWidth init 28
gkCoil2Level init 0.28
gkCoil2Detune init 3.5
gkCoilJitter init 30
gkCoilJitterRate init 3.5
gkFullPitchDepth init 0
gkFullPitchRate init 0.7
gkHoldRipple init 0.36
gkHumLevel init 0.45
gkHumPitch init 50
gkSparkLevel init 0.41
gkSparkRate init 31
gkSparkTone init 0.45
gkSparkTrigger init 2
gkOutputLevel init 0.72

; Only UI targets are polled at 10 Hz. Smoothing runs at k-rate in the instruments.
; Charge and charging come from gameplay and are read every k-cycle, including on discharge.
instr 1
    kReadUi metro 10
    if kReadUi == 1 then
        gkChargeLevel chnget "chargeLevel"
        gkChargePitch chnget "chargePitch"
        gkChargeRise chnget "chargeRise"
        gkChargeCurvePower chnget "chargeCurvePower"
        gkChargeDrive chnget "chargeDrive"
        gkCoilResonance chnget "coilResonance"
        gkCoilWave chnget "coilWave"
        gkCoilSaturation chnget "coilSaturation"
        gkCoilPulseWidth chnget "coilPulseWidth"
        gkCoil2Level chnget "coil2Level"
        gkCoil2Detune chnget "coil2Detune"
        gkCoilJitter chnget "coilJitter"
        gkCoilJitterRate chnget "coilJitterRate"
        gkFullPitchDepth chnget "fullPitchDepth"
        gkFullPitchRate chnget "fullPitchRate"
        gkHoldRipple chnget "holdRipple"
        gkHumLevel chnget "humLevel"
        gkHumPitch chnget "humPitch"
        gkSparkLevel chnget "sparkLevel"
        gkSparkRate chnget "sparkRate"
        gkSparkTone chnget "sparkTone"
        gkSparkTrigger chnget "sparkTrigger"
        gkOutputLevel chnget "outputLevel"
    endif
endin

opcode CoilVoice, ak, kkkkkkki
    kFreq, kRate, kCents, kPwBase, kLock, kSharedCents, kWave, iVoice xin
    ; Voice 2 intentionally drifts faster, with a shallower ramp-shape variation.
    kJitter rspline -1, 1, (0.2 + 0.1 * iVoice) * kRate, (2 + 0.3 * iVoice) * kRate
    iWidth = 0.16 - 0.03 * iVoice
    kWidth rspline -iWidth, iWidth, 0.35 + 0.1 * iVoice, 2.4 + 0.4 * iVoice
    kPw limit kPwBase + kWidth * kLock, 0.05, 0.65
    kFreqMod = kFreq * cent(kCents * kJitter * kLock + kSharedCents)
    aTri vco2 1, kFreqMod, 4, kPw
    aPul vco2 1, kFreqMod, 2, kPw
    ; The pulse is about 5.5 dB louder. Compensate before crossfading to focus on timbre.
    aWave interp kWave
    xout aTri + (aPul * 0.53 - aTri) * aWave, kFreqMod
endop

; Continuous coil, mains hum and spark emitter.
instr 10
    ; Keep the raw charge for detecting a reset and smooth the copy that drives the sound.
    kRequestedCharge limit chnget:k("charge"), 0, 1
    kCharge portk kRequestedCharge, 0.021
    kCharging portk limit(chnget:k("charging"), 0, 1), 0.035
    ; Clamp incoming controls before smoothing. The portk time is a half-time in seconds:
    ; 0.035 halves the remaining distance after 35 ms. The optional last argument is the initial value.
    kLevel portk limit(gkChargeLevel, 0, 1), 0.025
    kBase portk limit(gkChargePitch, 35, 180), 0.035, 62
    ; Rise sets the total climb in octaves. Curve power distributes it across the charge ramp.
    kRise portk limit(gkChargeRise, 0, 3.5), 0.035, 2.2
    kCurvePower portk limit(gkChargeCurvePower, -2, 4), 0.035, 1
    ; Drive sets how much the filter opens with charge. The shape knob is shown as a percentage.
    kDrive portk limit(gkChargeDrive, 0, 1), 0.032
    kResonance portk limit(gkCoilResonance, 0, 0.9), 0.035
    kWave portk limit(gkCoilWave, 0, 1), 0.035
    kSaturation portk limit(gkCoilSaturation, 0, 4), 0.035, 0.65
    kPulseWidth portk limit(gkCoilPulseWidth, 10, 50) * 0.01, 0.035, 0.28
    ; Detune is in Hz so it directly sets the beat rate between unmodulated voices.
    kSecondLevel portk limit(gkCoil2Level, 0, 1), 0.025
    kDetuneHz portk limit(gkCoil2Detune, -20, 20), 0.035
    ; Jitter is random pitch drift. The full-charge LFO gives regular pitch motion near the top.
    kJitter portk limit(gkCoilJitter, 0, 100), 0.035
    kJitterRate portk limit(gkCoilJitterRate, 0.1, 12), 0.035, 3.5
    kFullPitchDepth portk limit(gkFullPitchDepth, 0, 50), 0.035
    kFullPitchRate portk limit(gkFullPitchRate, 0.2, 8), 0.035, 0.7
    ; Ripple is amplitude variation. The hum and spark clock share a 50 or 60 Hz setting.
    kRipple portk limit(gkHoldRipple, 0, 1), 0.035
    kHumLevel portk limit(gkHumLevel, 0, 1), 0.035
    kMains = gkHumPitch < 55 ? 50 : 60
    ; Spark level, event density and brightness are independent. The trigger mode switches discretely.
    kSpark portk limit(gkSparkLevel, 0, 1), 0.035
    kRate portk limit(gkSparkRate, 0, 80), 0.035
    kSparkTone portk limit(gkSparkTone, 0, 1), 0.035
    kSparkTrigger = gkSparkTrigger

    ; Normalize the 93% to 98.5% charge window to x = 0..1.
    ; x*x*(3 - 2*x) is smoothstep, an S-curve with zero slope at both ends. Invert it
    ; to fade out jitter, shape variation and ripple while the base pitch can still rise.
    kLockPosition limit (kCharge - 0.93) / 0.055, 0, 1
    kLock = 1 - kLockPosition * kLockPosition * (3 - 2 * kLockPosition)
    ; Below 0.5, map the knob to a small positive exponent. For example, -2 maps to 1/12.
    ; This gives an earlier climb while keeping the curve defined at zero charge.
    kExponent = kCurvePower >= 0.5 ? kCurvePower : 0.5 / (2 - 2 * kCurvePower)
    ; The contour is the fraction of the climb in octaves. At half charge, power 1 gives 50%,
    ; power 0.5 gives about 71%, and power 2 gives 25%. A factor of 2 raises pitch by one octave.
    kContour = kCharge ^ kExponent
    kPitch = kBase * (2 ^ (kRise * kContour))
    ; Fade in one shared sine vibrato as individual pitch drift dies away.
    kFullPitchLfo lfo 1, kFullPitchRate, 0
    kFullPitchOffset = kFullPitchLfo * kFullPitchDepth * (1 - kLock)
    ; Keep 30% of the shape offset at full charge. A knob at 28% settles at 43.4%.
    kPwBase = 0.5 + (kPulseWidth - 0.5) * (0.3 + 0.7 * kLock)
    aFirst, kPitch1 CoilVoice kPitch, kJitterRate, kJitter, kPwBase, kLock, kFullPitchOffset, kWave, 0
    aSecond, kPitch2 CoilVoice max(15, kPitch + kDetuneHz), kJitterRate, kJitter, kPwBase, kLock, kFullPitchOffset, kWave, 1
    if kRequestedCharge > 0 then
        ; Latch the modulated pitch until Unity starts charging again.
        gkStoredPitch = kPitch1
    endif
    ; Interpolate the volume controls to audio rate for the sample-by-sample multiplication.
    aLevel1 interp kLevel
    aLevel2 interp kSecondLevel

    ; Use the previous k-cycle's spark kick so scheduling stays after the signal path.
    kArcKick init 0
    ; Open the low-pass as energy builds, with a short extra sweep on sparks. The 0.4 * sr cap
    ; keeps the cutoff below Nyquist at different sample rates. Resonance also grows with charge.
    kCutoff limit 220 + (1200 + 11100 * kDrive) * kCharge + 2200 * kArcKick, 100, sr * 0.4
    kRes = min(0.9, 0.14 + kResonance * (0.45 + 0.55 * kCharge))
    ; Filter the two voices together. Increase the input drive of tanh near full charge
    ; to round off peaks and add harmonics.
    aCoil moogladder aFirst * aLevel1 + aSecond * aLevel2, kCutoff, kRes
    aCoil = tanh(aCoil * (1 + kSaturation * kCharge ^ 3))
    ; The 0.68 power brings up the coil sooner than a linear gain ramp. Add amplitude ripple
    ; around that gain, reduce the ripple during the climb, and fade it out near full charge.
    kRippleShape rspline -1, 1, 2, 8
    aCoilGain interp 0.72 * kCharge ^ 0.68 * (1 + 0.35 * kRipple * kRippleShape * (1 - 0.7 * kCharging) * kLock)

    ; A narrow pulse adds upper harmonics so the mains hum carries on small speakers.
    ; The low-pass lets more of those harmonics through as charge increases.
    kHumPw rspline 0.06, 0.17, 0.3, 1.2
    aHum vco2 1, kMains, 2, kHumPw
    aHum butterlp aHum, min(1100 + 2800 * kCharge, sr * 0.4)
    aHumGain interp 0.2 * kHumLevel * kCharge ^ 0.68
    aTone = aCoil * aCoilGain + aHum * aHumGain
    ; Send the same continuous tone to both sides. Individual sparks supply the stereo spread.
    gaLeft += aTone
    gaRight += aTone

    ; Spark density scales with the amount of charge. While charging, add a burst term.
    ; Cubing the random value favours low densities and makes strong bursts rarer.
    kBurst randomi 0, 1, 7
    kDensity = kRate * kCharge * (0.55 + kCharging * (0.1 + 1.9 * kBurst ^ 3))
    ; The 1.45 power keeps individual sparks quieter in the early part of the charge.
    kArcGain = kSpark * kCharge ^ 1.45
    ; The mains clock offers two trigger slots per cycle, at 100 or 120 Hz.
    kCrest metro 2 * kMains
    kArcCount = 0
    ; Random mode can trigger at any control tick. Mains-synced mode only triggers on clock ticks.
    ; Skip very quiet sparks in either mode to avoid spending voices on them.
    if kSparkTrigger == 1 then
        kRandomArc dust 1, kDensity
        kArcCount = (kRandomArc > 0 && kArcGain > 0.001 ? 1 : 0)
    elseif kCrest == 1 && kArcGain > 0.001 then
        ; Convert sparks per second to sparks per clock tick. Schedule the whole part and use
        ; the fraction as the chance of one extra spark: 30 sparks/s at 100 Hz gives a 30% chance per tick.
        kExpected = kDensity / (2 * kMains)
        kArcCount = int(kExpected + random:k(0, 1))
    endif
    ; A new arc briefly opens the coil filter. The kick decays with an 8 ms time constant,
    ; and simultaneous arcs share a single kick so they cannot stack the cutoff boost.
    iArcKickDecay = exp(-1 / (kr * 0.008))
    kArcKick = max(kArcKick * iArcKickDecay, min(1, kArcCount) * kArcGain)
    ; Each event launches instr 3 immediately. Its p4, p5 and p6 carry charge, gain and tone.
    while kArcCount > 0 do
        schedkwhen 1, 0, giArcVoices, 3, 0, giArcSeconds, kCharge, kArcGain, kSparkTone
        kArcCount -= 1
    od
endin

; Unity triggers the discharge with the released charge in p4. The sweep starts at the latched coil pitch.
instr 2
    iCharge limit p4, 0, 1
    ; Read the controls once at the start of this voice so editing a slider affects the next discharge.
    iLevel limit chnget:i("dischargeLevel"), 0, 1
    ; Convert milliseconds to seconds. A partial charge uses between 55% and 100% of the set duration.
    iDuration = 0.001 * limit(chnget:i("dischargeMs"), 80, 1000) * (0.55 + 0.45 * iCharge)
    ; Start from the last coil pitch, then transpose it by the discharge offset in semitones.
    iPitchOffset limit chnget:i("dischargePitch"), -24, 24
    iPitch = max(20, i(gkStoredPitch) * semitone(iPitchOffset))
    iSnap limit chnget:i("dischargeSnap"), 0, 1
    iTone limit chnget:i("sparkTone"), 0, 1
    ; Replace the placeholder duration in the host event with the calculated lifetime.
    p3 = iDuration

    ; Give the discharge a fast exponential fall followed by a quiet tail. The pitch falls
    ; to 12% of its start, with a 20 Hz floor, and stays there for the final 16% of the voice.
    kEnv expseg 1, iDuration * 0.7, 0.012, iDuration * 0.3, 0.001
    kSweep expseg iPitch, iDuration * 0.84, max(20, iPitch * 0.12), iDuration * 0.16, max(20, iPitch * 0.12)
    ; Keep the ramp shape moving while the pitch falls. Close the low-pass as the envelope falls
    ; so the body gets darker as well as quieter.
    kPw rspline 0.08, 0.42, 3, 11
    aBody vco2 1, kSweep, 4, kPw
    aBody moogladder aBody, min(300 + 6200 * kEnv, sr * 0.4), 0.45
    ; Use a 2 ms fade-in to soften the onset of the body.
    aAttack linseg 0, 0.002, 1, iDuration - 0.002, 1
    aDecay interp kEnv
    ; The same decay slows the spark clock and reduces each spark's gain as the discharge fades.
    kTrig metro 240 * kEnv
    kArcGain = 0.9 * iSnap * iLevel * sqrt(iCharge) * kEnv
    if kArcGain > 0.001 then
        schedkwhen kTrig, 0, giArcVoices, 3, 0, giArcSeconds, iCharge, kArcGain, iTone
    endif
    ; Square-root scaling keeps partial discharges more audible than a linear gain ramp.
    ; The body stays centred and sends a quarter of its signal to the stereo room buses.
    aOut = aBody * aAttack * aDecay * 0.65 * sqrt(iCharge) * iLevel
    gaLeft += aOut
    gaRight += aOut
    gaRoomLeft += aOut * 0.25
    gaRoomRight += aOut * 0.25
endin

; One spark: a short impulse excites a waveguide and two comb resonances with per-voice tuning and pan.
instr 3
    iCharge limit p4, 0, 1
    ; Vary the loudness at note start so repeated sparks have different accents.
    iGain = p5 * random:i(0.4, 1)
    iTone limit p6, 0, 1
    ; A zero interval gives one impulse. High-pass it and feed a randomly tuned feedback delay
    ; with a low-pass in the loop. The short ringing response gives the spark a pitched edge.
    aClick mpulse iGain, 0
    aClick butterhp aClick, 600
    aClick wguide1 aClick, cpsoct(random:i(9.5, 13.2)), sr / 4, 0.55

    ; Shorter delays make the arcs brighter at high tone and high charge.
    iDelayScale = (1.45 - 0.95 * iTone) * (1 - 0.22 * iCharge)
    iDelay1 = max(1 / sr, random:i(0.00018, 0.0042) * iDelayScale)
    iDelay2 = max(1 / sr, random:i(0.00018, 0.0042) * iDelayScale)
    ; Give the two combs different delay lengths to colour the same click. The 13 ms and 7 ms
    ; arguments are the times to decay by 60 dB. The delay lengths are the last arguments.
    ; Contract each delay during the spark. Bright arcs sweep further in the same 60 ms.
    iDelayEnd = 0.85 - 0.26 * iTone - 0.12 * iCharge
    kDelayRatio linseg 1, p3, iDelayEnd
    ; The longest possible starting delay is 0.0042 * 1.45 seconds.
    aComb1 vcomb aClick, 0.013, max(1 / sr, iDelay1 * kDelayRatio), 0.0061
    aComb2 vcomb aClick, 0.007, max(1 / sr, iDelay2 * kDelayRatio), 0.0061
    ; Reduce low-end build-up after summing and fade the voice to zero at the end of its note.
    aArc butterhp (aComb1 + aComb2) * 0.4, 300
    aEnv linseg 1, p3, 0
    ; Choose a position and room send once per spark so a burst spreads across the stereo field.
    aLeft, aRight pan2 aArc * aEnv, random:i(0.12, 0.88)
    gaLeft += aLeft
    gaRight += aRight
    iRoomGain random 0.17, 0.33
    gaRoomLeft += aLeft * iRoomGain
    gaRoomRight += aRight * iRoomGain
endin

; Mix the dry and room buses once per block, then clear them for the next block.
instr 99
    ; Smooth the master gain before applying it sample by sample.
    kOutput portk limit(gkOutputLevel, 0, 1), 0.025
    aOutput interp kOutput
    ; Only signals sent to the room buses excite the reverb. Blend the return with the dry mix
    ; and use tanh to round off peaks after the two are summed.
    aRoomLeft, aRoomRight reverbsc gaRoomLeft, gaRoomRight, 0.7, min(6500, sr * 0.4)
    out 0.88 * tanh(gaLeft + 0.55 * aRoomLeft) * aOutput, 0.88 * tanh(gaRight + 0.55 * aRoomRight) * aOutput
    ; Clear the input buses for the next block. The reverb keeps its own internal tail.
    clear gaLeft, gaRight, gaRoomLeft, gaRoomRight
endin
</CsInstruments>
<CsScore>
; Start the control reader, continuous emitter and master mix at time zero.
i 1 0 z
i 10 0 z
i 99 0 z
</CsScore>
</CsoundSynthesizer>
