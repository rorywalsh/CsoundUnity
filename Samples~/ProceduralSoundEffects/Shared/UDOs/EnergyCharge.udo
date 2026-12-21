; SPDX-License-Identifier: MIT
; =============================================================================
; EnergyCharge.udo — Modular Expressive Energy Charge & Discharge DSP (Csound 7)
; =============================================================================
; Zero-global-bus reusable Csound 7 UDO library for sci-fi, arcane, electric,
; mechanical, and plasma energy build-up, sustained hold, full-charge lock cues,
; sparks, and multi-layer discharges.
;
; Architecture:
;   1. `EnergyCoilVoice`      : Single anti-aliased tri/pulse `vco2` + FM/PM plasma
;                               carrier with smoothstep-locked jitter & PWM drift.
;   2. `EnergyCoilCore`       : Dual-voice stereo coil + harmonic interval + sub-octave
;                               + stereo `moogladder` sweep + harmonic saturation.
;   3. `EnergyHumLayer`       : 50/60 Hz mains hum + 2nd-harmonic transformer buzz.
;   4. `EnergyPlasmaAir`      : Stereo rising ionized-air / turbine / void aspiration.
;   5. `EnergyPulseRotor`     : Charge-accelerating rhythmic pulse / stereo rotor LFO.
;   6. `EnergyShimmerLayer`   : High-band crystalline / arcane harmonic micro-pings.
;   7. `EnergySparkVoice`     : Stereo `wguide1` + contracting dual-`vcomb` electric arc.
;   8. `EnergyLockCue`        : Full-charge lock feedback (Relay / Crystal / Target Lock).
;   9. `EnergyDischargeVoice` : Multi-layer discharge (Sub-Boom + Crack + Stereo Sweep).
;  10. `EnergyMasterReturn`   : Auto-gating master sum + soft saturation ceiling.
; =============================================================================
#ifndef CSU_ENERGY_CHARGE_UDO
#define CSU_ENERGY_CHARGE_UDO ##

#include "Core/SoftLimit.udo"
; Preload nested dependencies for the Csound CLI relative path resolver.
#include "Core/Spatial.udo"
#include "Elements/Air.udo"

; -----------------------------------------------------------------------------
; 1. EnergyCoilVoice
; Anti-aliased triangle-to-pulse `vco2` oscillator blended with optional FM/PM
; plasma/metallic modulation. Smoothstep `kLock` fades out random jitter & PWM
; drift as the coil locks into full charge.
; -----------------------------------------------------------------------------
opcode EnergyCoilVoice(kFreq:k, kRate:k, kCents:k, kPwBase:k, kLock:k, kSharedCents:k, kWave:k, kFmDepth:k, kFmRatio:k, kCharge:k, iVoice:i):(a, k)
  kJitter  rspline -1, 1, (0.20 + 0.10 * iVoice) * max(kRate, 0.05), (2.0 + 0.30 * iVoice) * max(kRate, 0.05)
  iWidth   = 0.16 - 0.03 * iVoice
  kWidth   rspline -iWidth, iWidth, 0.35 + 0.10 * iVoice, 2.4 + 0.40 * iVoice
  kPw      = limit(kPwBase + kWidth * kLock, 0.05, 0.65)
  kFreqMod = limit(kFreq * cent(kCents * kJitter * kLock + kSharedCents), 15, sr * 0.38)

  aTri     vco2 1, kFreqMod, 4, kPw
  aPul     vco2 1, kFreqMod, 2, kPw
  ; Compensate pulse loudness (+5.5 dB over triangle) before crossfading so wave morph focuses on timbre.
  aWave    interp kWave
  aBase    = aTri + (aPul * 0.53 - aTri) * aWave

  ; Optional FM/PM plasma/bell/metallic layer: blooms nonlinearly with charge (kCharge^1.45)
  ; so early charge starts pure and grows fierce/crystalline near full charge.
  kFmEff   = limit(kFmDepth, 0, 1) * (kCharge ^ 1.35)
  aOut     = aBase
  if kFmEff > 0.002 then
    kModF  = limit(kFreqMod * limit(kFmRatio, 0.25, 8.0), 15, sr * 0.38)
    kIdx   = kFmEff * (1.2 + 5.2 * kCharge) * (1.0 + 0.06 * iVoice)
    aMod   poscil kIdx * kModF, kModF
    aFm    poscil 0.82, limit(kFreqMod + aMod, 15, sr * 0.42)
    ; Crossfade smoothly into FM richness without losing fundamental body.
    aFmW   interp limit(kFmEff * 0.85, 0, 0.85)
    aOut   = aBase * (1 - aFmW * 0.45) + aFm * aFmW
  endif

  xout(aOut, kFreqMod)
endop

; -----------------------------------------------------------------------------
; 2. EnergyCoilCore
; Stereo dual-oscillator charge core with:
;   - Harmonic interval (`kCoil2Semi`, -24..+24 st) + linear beat detune (`kCoil2Detune` Hz)
;   - Clean sub-octave weight (`kSubLevel`) for heavy reactors/cannons/voids
;   - FM plasma/metallic/crystal texture (`kFmDepth`, `kFmRatio`)
;   - Charge-expanding stereo width (`kStereoWidth`, decorrelated L/R pan & filter spread)
; Returns `(aCoilL, aCoilR, kHeldPitch, kLock, kPitch)`.
; -----------------------------------------------------------------------------
opcode EnergyCoilCore(kCharge:k, kCharging:k, kLevel:k, kBase:k, kRise:k, kCurvePower:k, \
                      kDrive:k, kResonance:k, kWave:k, kSaturation:k, kPulseWidth:k, \
                      kSecondLevel:k, kDetuneHz:k, kCoil2Semi:k, kSubLevel:k, \
                      kFmDepth:k, kFmRatio:k, kStereoWidth:k, \
                      kJitter:k, kJitterRate:k, kFullPitchDepth:k, kFullPitchRate:k, \
                      kRipple:k, kArcKick:k):(a, a, k, k, k)
  ; Smoothstep lock window (93%..98.5%): stabilizes jitter & ripple right at full charge.
  kLockPos  = limit((kCharge - 0.93) / 0.055, 0, 1)
  kLock     = 1 - kLockPos * kLockPos * (3 - 2 * kLockPos)
  kExponent = (kCurvePower >= 0.5 ? kCurvePower : 0.5 / (2 - 2 * kCurvePower))
  kContour  = kCharge ^ kExponent
  kPitch    = kBase * (2 ^ (kRise * kContour))

  ; Full-charge shared vibrato fades in as random jitter locks down.
  kFullLfo  lfo 1, max(kFullPitchRate, 0.05), 0
  kFullOff  = kFullLfo * kFullPitchDepth * (1 - kLock)
  kPwBase   = 0.5 + (kPulseWidth - 0.5) * (0.3 + 0.7 * kLock)

  kPitch2In = max(15, kPitch * semitone(limit(kCoil2Semi, -24, 24)) + kDetuneHz)
  aFirst, kPitch1 EnergyCoilVoice kPitch,    kJitterRate, kJitter, kPwBase, kLock, kFullOff, kWave, kFmDepth, kFmRatio, kCharge, 0
  aSecond, kPitch2 EnergyCoilVoice kPitch2In, kJitterRate, kJitter, kPwBase, kLock, kFullOff, kWave, kFmDepth, kFmRatio, kCharge, 1

  ; Optional clean sub-octave body (stays centered for solid low-end weight).
  aSub     poscil 0.65, limit(kPitch * 0.5, 18, sr * 0.25)
  aSubLvl  interp limit(kSubLevel, 0, 1)
  aLevel1  interp kLevel
  aLevel2  interp kSecondLevel

  ; The stereo spread grows with charge.
  kWid     = limit(kStereoWidth, 0, 1) * (0.28 + 0.72 * kCharge)
  aW       interp kWid
  aMixL    = aFirst * aLevel1 * (1.0 + 0.28 * aW) + aSecond * aLevel2 * (1.0 - 0.42 * aW) + aSub * aSubLvl
  aMixR    = aFirst * aLevel1 * (1.0 - 0.28 * aW) + aSecond * aLevel2 * (1.0 + 0.42 * aW) + aSub * aSubLvl

  ; Stereo moogladder sweep with subtle L/R cutoff offset for spacious depth.
  kCutBase = 220 + (1200 + 11100 * kDrive) * kCharge + 2200 * kArcKick
  kCutL    = limit(kCutBase * (1.0 - 0.07 * kWid), 100, sr * 0.40)
  kCutR    = limit(kCutBase * (1.0 + 0.07 * kWid), 100, sr * 0.40)
  kRes     = min(0.90, 0.14 + kResonance * (0.45 + 0.55 * kCharge))

  aCoilL   moogladder aMixL, kCutL, kRes
  aCoilR   moogladder aMixR, kCutR, kRes
  kSatDrv  = 1 + kSaturation * (kCharge ^ 3)
  aCoilL   = tanh(aCoilL * kSatDrv)
  aCoilR   = tanh(aCoilR * kSatDrv)

  kRipShp  rspline -1, 1, 2, 8
  kGainK   = 0.72 * (kCharge ^ 0.68) * (1 + 0.35 * kRipple * kRipShp * (1 - 0.7 * kCharging) * kLock)
  aGain    interp kGainK

  xout(aCoilL * aGain, aCoilR * aGain, kPitch1, kLock, kPitch)
endop

; -----------------------------------------------------------------------------
; 3. EnergyHumLayer
; 50/60 Hz mains hum + 2nd-harmonic transformer buzz that thickens
; under load as charge rises.
; -----------------------------------------------------------------------------
opcode EnergyHumLayer(kCharge:k, kHumLevel:k, kMains:k):a
  kHumPw   rspline 0.06, 0.17, 0.3, 1.2
  kHumPw   = limit(kHumPw, 0.02, 0.45)
  aHum1    vco2 1, kMains, 2, kHumPw
  aHum2    poscil 0.32 * (kCharge ^ 1.2), kMains * 2
  aHum     butterlp aHum1 + aHum2, min(1100 + 2800 * kCharge, sr * 0.40)
  aHumGain interp 0.20 * kHumLevel * (kCharge ^ 0.68)
  xout(aHum * aHumGain)
endop

; -----------------------------------------------------------------------------
; 4. EnergyPlasmaAir
; Stereo ionized-air / turbine / void-aspiration layer.
; Sweeps twin resonant stereo bands upwards with `kCharge`, morphing via `kAirTone`:
;   0.0..0.35 : Deep turbine / gravitational intake / reactor air rush
;   0.35..0.7 : Ionized plasma hiss / repulsor jet wash
;   0.7..1.0  : High-voltage corona / laser beam whistle / arcane wind
; -----------------------------------------------------------------------------
opcode EnergyPlasmaAir(kCharge:k, kCharging:k, kAirLevel:k, kAirTone:k, kStereoWidth:k):(a, a)
  aOutL = 0
  aOutR = 0
  if kAirLevel > 0.001 && kCharge > 0.0005 then
    aN1      noise 1, 0
    aN2      noise 1, 0
    kTone    = limit(kAirTone, 0, 1)
    kSwirlL  rspline 0.86, 1.16, 1.4, 5.2
    kSwirlR  rspline 0.86, 1.16, 1.6, 5.8
    ; Band 1: main rising air/turbine body (260 Hz -> 4200 Hz).
    kFc1     = limit((260 + 1800 * kTone) * (1.0 + (1.8 + 2.4 * kTone) * (kCharge ^ 1.25)), 180, sr * 0.38)
    kBw1     = limit(kFc1 * (0.65 - 0.35 * kTone), 90, 2600)
    aAir1L   butterbp aN1, limit(kFc1 * kSwirlL, 140, sr * 0.39), kBw1
    aAir1R   butterbp aN2, limit(kFc1 * kSwirlR, 140, sr * 0.39), kBw1

    ; Band 2: upper ionized corona / jet-whine harmonic tracking steeper with charge.
    kFc2     = limit(kFc1 * (1.95 + 0.90 * kTone), 480, sr * 0.40)
    kBw2     = limit(kFc2 * (0.42 - 0.22 * kTone), 110, 2200)
    aAir2L   butterbp aN1, limit(kFc2 * kSwirlR, 300, sr * 0.41), kBw2
    aAir2R   butterbp aN2, limit(kFc2 * kSwirlL, 300, sr * 0.41), kBw2

    ; Bring the intake forward while charging.
    kEnv     = limit(kAirLevel, 0, 1) * (kCharge ^ 0.95) * (0.78 + 0.34 * kCharging) * 0.42
    aEnv     interp kEnv
    kMid     = 1.0 - 0.65 * limit(kStereoWidth, 0, 1)
    aRawL    = (aAir1L * 0.85 + aAir2L * (0.35 + 0.55 * kTone)) * aEnv
    aRawR    = (aAir1R * 0.85 + aAir2R * (0.35 + 0.55 * kTone)) * aEnv
    aMono    = (aRawL + aRawR) * 0.5
    aOutL    = aRawL * (1 - kMid) + aMono * kMid
    aOutR    = aRawR * (1 - kMid) + aMono * kMid
  endif
  xout(aOutL, aOutR)
endop

; -----------------------------------------------------------------------------
; 5. EnergyPulseRotor
; Charge-accelerating rhythmic pulse / turbine rotor / stutter modulator.
; Rate accelerates smoothly with charge (`0.38x -> 2.35x` of `kPulseRate`),
; and `kPulseShape` morphs from smooth breathing throb (0) to sharp chopper/lock
; gate (1) with optional stereo phase rotation (`kStereoWidth`).
; Returns `(aModL, aModR)` gain multipliers in `(0.08 .. 1.15)`.
; -----------------------------------------------------------------------------
opcode EnergyPulseRotor(kCharge:k, kPulseDepth:k, kPulseRate:k, kPulseShape:k, kStereoWidth:k):(a, a)
  aModL = 1
  aModR = 1
  kDep  = limit(kPulseDepth, 0, 1)
  if kDep > 0.001 then
    kRateEff = limit(kPulseRate * (0.38 + 1.97 * (kCharge ^ 1.30)), 0.4, 38.0)
    kPhL     phasor kRateEff
    ; A quarter-cycle offset moves the pulse between the speakers.
    kPhR     = frac(kPhL + 0.22 * limit(kStereoWidth, 0, 1))
    kSinL    = 0.5 + 0.5 * sin(kPhL * 6.2831853)
    kSinR    = 0.5 + 0.5 * sin(kPhR * 6.2831853)
    ; Morph smooth sine pulse (0) -> sharp energetic chopper/stutter (1).
    kExp     = 1.0 + 4.5 * limit(kPulseShape, 0, 1)
    kWaveL   = kSinL ^ kExp
    kWaveR   = kSinR ^ kExp
    ; Keep minimum floor so modulation feels rhythmic without dead silence clicks.
    kGainL   = (1 - kDep * 0.88) + kDep * 1.06 * kWaveL
    kGainR   = (1 - kDep * 0.88) + kDep * 1.06 * kWaveR
    aModL    interp kGainL
    aModR    interp kGainR
  endif
  xout(aModL, aModR)
endop

; -----------------------------------------------------------------------------
; 6. EnergyShimmerLayer
; High-band crystalline / arcane harmonic micro-pings tracking the coil's pitch.
; `kShimmerTone` morphs from pure celestial harmonic ratios (0: 2x, 3x, 4x, 6x)
; to shimmering alien/crystal inharmonic partials (1: 2.32x, 3.76x, 5.41x, 7.18x).
; -----------------------------------------------------------------------------
opcode EnergyShimmerLayer(kCharge:k, kPitch:k, kShimmerLevel:k, kShimmerTone:k):(a, a)
  aOutL = 0
  aOutR = 0
  kLvl  = limit(kShimmerLevel, 0, 1)
  if kLvl > 0.001 && kCharge >= 0.12 then
    kActive = limit((kCharge - 0.12) / 0.88, 0, 1)
    kDen    = 6.0 + 34.0 * (kActive ^ 1.35)
    aImpL   dust 0.75, kDen
    aImpR   dust 0.75, kDen * 1.07

    kInh    = limit(kShimmerTone, 0, 1)
    kR1     = 2.00 + 0.32 * kInh
    kR2     = 3.00 + 0.76 * kInh
    kR3     = 4.00 + 1.41 * kInh
    kR4     = 6.00 + 1.18 * kInh

    ; Clamp partials comfortably inside crystalline register (900 Hz .. 0.38*sr).
    kBase   = limit(kPitch * 2.0, 420, 2200)
    kF1     = limit(kBase * kR1, 850,  sr * 0.36)
    kF2     = limit(kBase * kR2, 1250, sr * 0.37)
    kF3     = limit(kBase * kR3, 1750, sr * 0.38)
    kF4     = limit(kBase * kR4, 2400, sr * 0.39)

    kQ      = 28.0 + 26.0 * kActive
    aL      = mode(aImpL, kF1, kQ) * 0.55 + mode(aImpL, kF3, kQ * 1.15) * 0.45
    aR      = mode(aImpR, kF2, kQ) * 0.55 + mode(aImpR, kF4, kQ * 1.15) * 0.45
    aGain   interp kLvl * (kActive ^ 1.20) * 0.30
    aOutL   = aL * aGain
    aOutR   = aR * aGain
  endif
  xout(aOutL, aOutR)
endop

; -----------------------------------------------------------------------------
; 7. EnergySparkVoice
; Single stereo electric arc: high-passed impulse -> `wguide1` -> contracting
; dual `vcomb` resonances with random stereo pan.
; -----------------------------------------------------------------------------
opcode EnergySparkVoice(iCharge:i, iGainIn:i, iToneIn:i, iDur:i):(a, a)
  iChg        = limit(iCharge, 0, 1)
  iGain       = iGainIn * random:i(0.42, 1.0)
  iTone       = limit(iToneIn, 0, 1)
  aClick      mpulse iGain, 0
  aClick      butterhp aClick, 600
  aClick      wguide1 aClick, cpsoct(random:i(9.5, 13.2)), sr / 4, 0.55

  iDelayScale = (1.45 - 0.95 * iTone) * (1 - 0.22 * iChg)
  iDelay1     = max(1 / sr, random:i(0.00018, 0.0042) * iDelayScale)
  iDelay2     = max(1 / sr, random:i(0.00018, 0.0042) * iDelayScale)
  iDelayEnd   = 0.85 - 0.26 * iTone - 0.12 * iChg
  kDelayRatio linseg 1, iDur, iDelayEnd

  aComb1      vcomb aClick, 0.013, max(1 / sr, iDelay1 * kDelayRatio), 0.0061
  aComb2      vcomb aClick, 0.007, max(1 / sr, iDelay2 * kDelayRatio), 0.0061
  aArc        butterhp (aComb1 + aComb2) * 0.42, 300
  aEnv        linseg 1, iDur, 0
  aL, aR      pan2 aArc * aEnv, random:i(0.12, 0.88)
  xout(aL, aR)
endop

; -----------------------------------------------------------------------------
; 8. EnergyLockCue
; Tactile full-charge confirmation cue triggered once as charge locks at ~99%:
;   iStyle == 0 : Mechanical/Capacitor Relay Clack (crisp switch + coil snap)
;   iStyle == 1 : Crystalline Harmonic Lock Ping (pure fifth/octave chime)
;   iStyle == 2 : Sci-Fi Target Lock Double-Chirp (fast rising harmonic lock-on)
; Returns `(aL, aR, iDur)`.
; -----------------------------------------------------------------------------
opcode EnergyLockCue(iPitch:i, iLevel:i, iStyle:i):(a, a, i)
  iLvl  = limit(iLevel, 0, 1)
  iSt   = limit(round(iStyle), 0, 2)
  iF0   = limit(iPitch * 2.0, 420, 2400)
  aOutL = 0
  aOutR = 0
  iDur  = 0.14

  if iSt == 0 then
    ; Mechanical relay/capacitor lock clack: crisp dual-click + metallic housing ping.
    iDur  = 0.14
    aN    noise 1, 0
    aE1   expseg 1, 0.0008, 0.35, 0.004, 0.001
    aE2   delay aE1 * 0.72, 0.014
    aClk  butterbp aN * (aE1 + aE2), 2600, 1800
    aPing mode mpulse(1.4, 0), limit(iF0 * 1.5, 900, 3600), 18
    aSig  = (aClk * 1.15 + aPing * 0.45) * iLvl * 0.55
    aOutL = aSig
    aOutR = aSig * 0.94
  elseif iSt == 1 then
    ; Crystalline fifth+octave lock chime (radiant arcane / plasma-ready confirmation).
    iDur  = 0.52
    aE1   expseg 0.001, 0.003, 1.0, 0.12, 0.28, 0.38, 0.0005
    aE2   delay aE1 * 0.75, 0.032
    aC1   poscil aE1 * 0.42, limit(iF0 * 2.0, 900, 4200)
    aC2   poscil aE2 * 0.38, limit(iF0 * 3.0, 1350, 6200)
    aC3   poscil aE2 * 0.24, limit(iF0 * 4.0, 1800, 8200)
    aOutL = (aC1 + aC2 * 0.75 + aC3 * 0.55) * iLvl * 0.52
    aOutR = (aC1 * 0.85 + aC2 + aC3 * 0.80) * iLvl * 0.52
  else
    ; Two short rising tones signal full charge.
    iDur  = 0.24
    aE1   linseg 0, 0.003, 1, 0.042, 0.8, 0.015, 0
    aE2   linseg 0, 0.068, 0, 0.003, 1, 0.095, 0.4, 0.065, 0
    aB1   poscil aE1 * 0.45, limit(iF0 * 2.0, 1000, 3400)
    aB2   poscil aE2 * 0.50, limit(iF0 * 2.667, 1330, 4500)
    aOutL = (aB1 + aB2) * iLvl * 0.48
    aOutR = aOutL * 0.96
  endif
  xout(aOutL, aOutR, iDur)
endop

; -----------------------------------------------------------------------------
; 9. EnergyDischargeVoice
; Multi-archetype coherent discharge starting from the exact latched coil pitch:
;   iStyle == 0 : Coil Plunge     (classic downward coil sweep + optional snap/boom)
;   iStyle == 1 : Railgun Whip    (supersonic ballistic pitch-whip + plasma crack + FM bite)
;   iStyle == 2 : Turbine Vent    (decelerating rotor spool-down + pressurized AirDeparture vent)
;   iStyle == 3 : Crystal Nova    (radiant harmonic bloom + stereo crystalline bell shower)
;   iStyle == 4 : Void Implosion  (75 ms reverse gravity suction -> cavernous sub detonation)
;   iStyle == 5 : Laser Burst     (tight chirped triple sci-fi pulse burst, crisp & surgical)
; Also responds to `iAirTone`, `iCoil2Semi`, `iShimmer`, `iShimmerTone`, `iPulseRate`
; so every discharge sounds unmistakably born from its charge timbre.
; Returns `(aL, aR, iDur, kEnv)` so caller can also drive spark bursts cleanly.
; -----------------------------------------------------------------------------
opcode EnergyDischargeVoice(iCharge:i, iStartPitch:i, iLevel:i, iMs:i, iPitchOffSemi:i, \
                            iFmDepth:i, iFmRatio:i, iBoom:i, iCrack:i, iAir:i, \
                            iStyle:i, iAirTone:i, iCoil2Semi:i, iShimmer:i, iShimmerTone:i, iPulseRate:i):(a, a, i, k)
  iChg   = limit(iCharge, 0.01, 1)
  iLvl   = limit(iLevel, 0, 1)
  iSt    = limit(round(iStyle), 0, 5)
  iDur   = 0.001 * limit(iMs, 80, 1200) * (0.55 + 0.45 * iChg)
  iF0    = max(24, iStartPitch * semitone(limit(iPitchOffSemi, -24, 24)))
  iRoot  = sqrt(iChg)
  iATone = limit(iAirTone, 0, 1)
  iSemi  = limit(iCoil2Semi, -24, 24)
  iShm   = limit(iShimmer, 0, 1)
  iShmT  = limit(iShimmerTone, 0, 1)
  iPRate = limit(iPulseRate <= 0.1 ? 4.5 : iPulseRate, 0.8, 16)

  aCoreL = 0
  aCoreR = 0
  kEnv   expseg 1, iDur * 0.70, 0.012, iDur * 0.30, 0.001

  if iSt == 0 then
    ; --- STYLE 0: COIL PLUNGE (Classic downward electric coil discharge) ---
    kSweep expseg iF0, iDur * 0.84, max(20, iF0 * 0.12), iDur * 0.16, max(20, iF0 * 0.12)
    kPwL   rspline 0.08, 0.42, 3, 11
    kPwR   rspline 0.08, 0.42, 3.5, 12
    aBodyL vco2 1, kSweep, 4, limit(kPwL, 0.03, 0.48)
    aBodyR vco2 1, kSweep * 1.008, 4, limit(kPwR, 0.03, 0.48)
    if iFmDepth > 0.02 then
      kModF  = limit(kSweep * limit(iFmRatio, 0.25, 8.0), 20, sr * 0.38)
      aMod   poscil kModF * limit(iFmDepth, 0, 1) * 4.2 * kEnv, kModF
      aFmR   poscil 0.72, limit(kSweep + aMod, 20, sr * 0.42)
      aBodyL = aBodyL * 0.65 + aFmR * 0.55
      aBodyR = aBodyR * 0.65 + aFmR * 0.55
    endif
    kCut   = min(300 + 6800 * kEnv, sr * 0.40)
    aBodyL moogladder aBodyL, kCut, 0.45
    aBodyR moogladder aBodyR, kCut * 1.04, 0.45
    aAtk   linseg 0, 0.002, 1, max(0.01, iDur - 0.002), 1
    aDec   interp kEnv
    aCoreL = aBodyL * aAtk * aDec * 0.62
    aCoreR = aBodyR * aAtk * aDec * 0.62

  elseif iSt == 1 then
    ; --- STYLE 1: RAILGUN WHIP (Supersonic ballistic pitch-whip + metallic FM snap) ---
    ; Fast 24 ms ballistic whip from high overtone down through coil pitch -> metallic plasma recoil.
    aWhipF expseg limit(iF0 * 9.5, 2200, 7600), 0.024, limit(iF0 * 0.85, 90, 900), max(0.04, iDur - 0.024), max(38, iF0 * 0.16)
    aWhipE expseg 0.001, 0.001, 1.0, 0.028, 0.42, max(0.04, iDur - 0.029), 0.0008
    aModW  poscil aWhipF * limit(iFmRatio, 0.5, 6.0) * (1.8 + 4.5 * limit(iFmDepth, 0, 1)) * aWhipE, limit(aWhipF * limit(iFmRatio, 0.5, 6.0), 40, sr * 0.40)
    aW1    poscil aWhipE * 0.85, limit(aWhipF + aModW, 30, sr * 0.42)
    aW2    poscil aWhipE * 0.68, limit(aWhipF * 1.014 - aModW * 0.85, 30, sr * 0.42)
    ; Tight supersonic shockwave crackle right behind the whip
    aZapN1 noise 1, 0
    aZapN2 noise 1, 0
    aZapE  expseg 1, 0.004, 0.55, 0.045, 0.02, max(0.03, iDur - 0.049), 0.0005
    aZapL  butterbp aZapN1 * aZapE, limit(3200 + 2800 * iATone, 1200, 7500), 2200
    aZapR  butterbp aZapN2 * aZapE, limit(3550 + 2800 * iATone, 1200, 7800), 2200
    iZapWeight = 0.85
    iArcDrive  = 1.45
    iArcTrim   = 0.66
    aCoreL = tanh((aW1 + aZapL * iZapWeight) * iArcDrive) * iArcTrim
    aCoreR = tanh((aW2 + aZapR * iZapWeight) * iArcDrive) * iArcTrim

  elseif iSt == 2 then
    ; --- STYLE 2: TURBINE VENT (Decelerating rotor spool-down + pressurized vent rush) ---
    kSpool expseg iF0 * 1.15, iDur * 0.88, max(24, iF0 * 0.18), iDur * 0.12, max(22, iF0 * 0.15)
    kRotF  expseg iPRate * 2.4, iDur * 0.90, max(1.2, iPRate * 0.35), iDur * 0.10, 1.0
    kRotPh phasor kRotF
    kRotL  = 0.58 + 0.42 * sin(kRotPh * 6.2831853)
    kRotR  = 0.58 + 0.42 * sin((kRotPh + 0.25) * 6.2831853)
    aTurbL vco2 0.72, kSpool, 4, 0.30
    aTurbR vco2 0.72, kSpool * semitone(iSemi * 0.5) * 1.006, 4, 0.34
    kTCut  = limit(360 + (2200 + 3800 * iATone) * (kEnv ^ 0.75), 140, sr * 0.38)
    aTurbL butterlp aTurbL, kTCut
    aTurbR butterlp aTurbR, kTCut * 1.06
    ; Pressurized steam/jet valve burst (frequency-shaped strongly by `iATone`:
    ; dark hydraulic/reactor pressure dump at 0.15..0.30 -> bright jet exhaust at 0.50..0.90)
    aVN1   noise 1, 0
    aVN2   noise 1, 0
    kVCut  expseg limit(480 + 4200 * (iATone ^ 1.35), 340, 6200), iDur * 0.85, limit(160 + 680 * iATone, 140, 1400), iDur * 0.15, 160
    aVentL butterbp aVN1, kVCut, kVCut * (0.65 + 0.25 * iATone)
    aVentR butterbp aVN2, kVCut * 1.07, kVCut * (0.65 + 0.25 * iATone)
    aVentL butterlp aVentL, limit(1600 + 8200 * iATone, 1200, sr * 0.40)
    aVentR butterlp aVentR, limit(1750 + 8200 * iATone, 1200, sr * 0.40)
    aVEnv  expseg 0.001, 0.008, 1.0, iDur * 0.55, 0.34, max(0.04, iDur * 0.44), 0.001
    aRL    interp kRotL
    aRR    interp kRotR
    aCoreL = (aTurbL * 0.55 + aVentL * 0.95) * aVEnv * aRL * 0.74
    aCoreR = (aTurbR * 0.55 + aVentR * 0.95) * aVEnv * aRR * 0.74

  elseif iSt == 3 then
    ; --- STYLE 3: CRYSTAL NOVA (Radiant harmonic bloom + stereo crystalline bell shower) ---
    ; A rising chord with bell partials.
    iDur   = max(iDur, 0.55)
    kNEnv  expseg 0.001, 0.006, 1.0, iDur * 0.35, 0.42, max(0.08, iDur * 0.64), 0.0008
    iHarm2 = semitone(iSemi != 0 ? iSemi : 7)
    iR1    = 2.00 + 0.32 * iShmT
    iR2    = 3.00 + 0.76 * iShmT
    iR3    = 4.00 + 1.41 * iShmT
    kChF1  expseg limit(iF0 * 1.0, 120, 1800), 0.055, limit(iF0 * 1.5, 180, 2600), max(0.08, iDur - 0.055), limit(iF0 * 1.48, 180, 2600)
    aC1    poscil kNEnv * 0.42, kChF1
    aC2    poscil kNEnv * 0.36, limit(kChF1 * iHarm2, 160, sr * 0.38)
    aC3    poscil (kNEnv ^ 1.4) * 0.30, limit(kChF1 * iR1, 400, sr * 0.39)
    aC4    poscil (kNEnv ^ 1.6) * 0.24, limit(kChF1 * iR2, 600, sr * 0.40)
    ; Dust impulses excite narrow resonances.
    aSpL   dust 0.9, 55 * (0.25 + 0.75 * kNEnv)
    aSpR   dust 0.9, 58 * (0.25 + 0.75 * kNEnv)
    iB1    = limit(iF0 * iR1 * 2.0, 1100, sr * 0.36)
    iB2    = limit(iF0 * iR2 * 2.0, 1650, sr * 0.38)
    iB3    = limit(iF0 * iR3 * 1.8, 2300, sr * 0.39)
    aShL   = (mode(aSpL, iB1, 48) * 0.55 + mode(aSpL, iB3, 55) * 0.45) * (0.35 + 0.65 * iShm)
    aShR   = (mode(aSpR, iB2, 50) * 0.55 + mode(aSpR, iB3 * 1.07, 55) * 0.45) * (0.35 + 0.65 * iShm)
    ; Delicate airy high sheen
    aHN1   noise 1, 0
    aHN2   noise 1, 0
    aAirL  butterbp aHN1, limit(4200 + 2600 * iATone, 2600, 8200), 1800
    aAirR  butterbp aHN2, limit(4600 + 2600 * iATone, 2600, 8600), 1800
    aCoreL = (aC1 + aC2 * 0.65 + aC3 + aShL * 0.58 + aAirL * kNEnv * 0.24) * 0.72
    aCoreR = (aC1 * 0.85 + aC2 + aC4 + aShR * 0.58 + aAirR * kNEnv * 0.24) * 0.72

  elseif iSt == 4 then
    ; --- STYLE 4: VOID IMPLOSION (75 ms reverse suction -> seismic sub detonation) ---
    iDur   = max(iDur, 0.78)
    iSucT  = 0.078
    iDetT  = max(0.15, iDur - iSucT)
    ; The reverse swell leaves a short gap before the impact.
    aSucE  linseg 0.02, iSucT * 0.82, 0.92, iSucT * 0.18, 0.0, iDetT, 0.0
    kSucF  expseg max(65, iF0 * 2.8), iSucT, 32, iDetT, 28
    aSucN  noise 1, 0
    aSucB  butterbp aSucN, limit(kSucF * 4.5, 180, 3200), 380
    aSucS  = (poscil(0.55, kSucF) + aSucB * 0.75) * aSucE
    ; The low impact and stereo FM ripple enter together.
    aDetE  linseg 0, iSucT + 0.012, 0, 0.005, 1.0, iDetT * 0.28, 0.48, iDetT * 0.70, 0.001
    aDetF  expseg 128, iSucT + 0.012, 128, 0.055, 42, max(0.08, iDetT - 0.067), 24
    ; [Design] Drive sets colour before saturation. Trim balances the saturated layer.
    iBassDrive = 1.85
    iBassTrim  = 0.82
    aSubD  = tanh(poscil(aDetE * 1.15, aDetF) * iBassDrive) * iBassTrim
    aFmM   poscil aDetF * 1.5 * 3.8 * aDetE, aDetF * 1.5
    aRipL  poscil aDetE * 0.42, limit(aDetF * 2.0 + aFmM, 24, sr * 0.35)
    aRipR  poscil aDetE * 0.42, limit(aDetF * 2.03 - aFmM * 0.9, 24, sr * 0.35)
    aRipL  butterlp aRipL, 1450
    aRipR  butterlp aRipR, 1580
    aCoreL = (aSucS * 0.75 + aSubD + aRipL) * 0.76
    aCoreR = (aSucS * 0.75 + aSubD + aRipR) * 0.76

  else
    ; --- STYLE 5: LASER BURST (Surgical tight triple chirped sci-fi pulse burst) ---
    iStep  = min(0.058, iDur * 0.24)
    aE1    expseg 0.001, 0.001, 1.0, iStep * 0.75, 0.04, iStep * 0.25, 0.0005
    aE2    delay aE1 * 0.84, iStep * 1.05
    aE3    delay aE1 * 0.62, iStep * 2.15
    aGate  = aE1 + aE2 + aE3
    ; Per-pulse crisp downward laser chirp via fast repeating phase
    kChF1  expseg limit(iF0 * 5.2, 1600, 5800), iStep * 0.9, limit(iF0 * 0.95, 220, 950), max(0.04, iDur - iStep * 0.9), 220
    aChF2  delay a(kChF1), iStep * 1.05
    aChF3  delay a(kChF1), iStep * 2.15
    aP1    poscil aE1 * 0.75, limit(kChF1, 180, sr * 0.40)
    aP2    poscil aE2 * 0.72, limit(aChF2, 180, sr * 0.40)
    aP3    poscil aE3 * 0.68, limit(aChF3, 180, sr * 0.40)
    ; Crisp high-band sizzle gated tightly to the 3 bursts
    aLN1   noise 1, 0
    aLN2   noise 1, 0
    aSzL   butterbp aLN1 * aGate, 4800, 2400
    aSzR   butterbp aLN2 * aGate, 5200, 2400
    aPulse = tanh((aP1 + aP2 + aP3) * 1.65)
    aCoreL = (aPulse * 0.65 + aSzL * 0.55) * 0.78
    aCoreR = (aPulse * 0.62 + aSzR * 0.55) * 0.78
  endif

  ; The discharge style sets the relative levels of boom, crack and air.
  ; Sub-Boom: skipped on Void Implosion (already built-in after suction) and reduced on Crystal/Laser.
  aBoom  = 0
  iBmW   = (iSt == 4 ? 0.0 : (iSt == 3 || iSt == 5 ? 0.35 : 1.0))
  if iBoom * iBmW > 0.005 then
    aBoomF expseg limit(max(iF0 * 0.45, 110), 85, 175), min(0.070, iDur * 0.32), 36, max(0.04, iDur * 0.68), 28
    aBoomE expseg 0.001, 0.002, 1.0, min(0.085, iDur * 0.35), 0.28, max(0.04, iDur * 0.65), 0.001
    iBoomDrive = 1.45
    iBoomTrim  = 0.52
    aBoom  = tanh(poscil(aBoomE, aBoomF) * iBoomDrive) * iBoomTrim * limit(iBoom, 0, 1) * iBmW
  endif

  ; A higher air tone brightens the release crack.
  aCrkL  = 0
  aCrkR  = 0
  iCkW   = (iSt == 4 ? 0.0 : (iSt == 3 ? 0.25 : 1.0))
  if iCrack * iCkW > 0.005 then
    aN1    noise 1, 0
    aN2    noise 1, 0
    aCrkE  expseg 1, 0.0010, 0.58, 0.011, 0.025, 0.045, 0.0005
    iHpC   = limit(700 + 2100 * iATone, 650, 3200)
    aCrkL  butterhp aN1 * aCrkE, iHpC
    aCrkR  butterhp aN2 * aCrkE, iHpC * 1.12
    aCrkL  butterlp aCrkL, min(5500 + 6500 * iATone, sr * 0.43)
    aCrkR  butterlp aCrkR, min(5800 + 6500 * iATone, sr * 0.43)
    aCrkL  = aCrkL * 0.58 * limit(iCrack, 0, 1) * iCkW
    aCrkR  = aCrkR * 0.58 * limit(iCrack, 0, 1) * iCkW
  endif

  ; The air tone sets the starting cutoff and pitch drop of the departing air.
  aWashL = 0
  aWashR = 0
  iAirW  = (iSt == 2 ? 0.85 : (iSt == 4 ? 0.30 : (iSt == 5 ? 0.22 : 0.45)))
  if iAir * iAirW > 0.005 then
    aNa    noise 1, 0
    iCut0  = limit(650 + (4600 * iATone) * (0.55 + 0.45 * iChg), 550, 6600)
    aWashL, aWashR AirDeparture aNa, iDur, 0.014, iCut0, 0.14 + 0.14 * iATone, 2.0 + 1.8 * iATone, 7.5, iDur * 0.04, iDur * 0.65, iAirW * limit(iAir, 0, 1), 0.42, 0.58, iDur * 1.8
  endif

  iScale = iRoot * iLvl
  aOutL  = (aCoreL + aBoom + aCrkL + aWashL) * iScale
  aOutR  = (aCoreR + aBoom + aCrkR + aWashR) * iScale
  xout(aOutL, aOutR, iDur, kEnv)
endop

; -----------------------------------------------------------------------------
; 10. EnergyMasterReturn
; Auto-gating master sum + unity-gain SoftLimitPair ceiling
; (no output at all once the charge has been idle for 3.2 s).
; -----------------------------------------------------------------------------
opcode EnergyMasterReturn(aDryL:a, aDryR:a, kGain:k):(a, a)
  kSigPeak maxk abs(aDryL) + abs(aDryR), 1, 1
  kTailSec init 0
  if kSigPeak > 1e-6 then
    kTailSec = 3.2
  elseif kTailSec > 0 then
    kTailSec = max(0, kTailSec - 1 / kr)
  endif

  if kTailSec <= 0 then
    aL = 0
    aR = 0
  else
    kOut      portk limit(kGain, 0, 1), 0.025
    aOut      interp kOut
    kGateFade = limit(kTailSec * 4.0, 0, 1)
    aMixL     = aDryL * aOut * kGateFade
    aMixR     = aDryR * aOut * kGateFade
    aL, aR    SoftLimitPair aMixL, aMixR, 0.92
  endif
  xout(aL, aR)
endop

#endif
