; SPDX-License-Identifier: MIT
; Arcane (element 5). Drone, particles and brightness-dependent collapse.
#ifndef CSU_ELEMENTS_ARCANE_UDO
#define CSU_ELEMENTS_ARCANE_UDO ##

#ifndef CSU_ELEMENTS_AIR_UDO
#include "Air.udo"
#endif
#ifndef CSU_CORE_SPATIAL_UDO
#include "../Core/Spatial.udo"
#endif

; -----------------------------------------------------------------------------
; ElemArcaneBed (Element 5)
; Living 5-voice breathing harmonic choir + evolving vowel formants (Uuu/Ooo/Aaa)
; + Void abyssal pulse (low brightness) + optional sub-octave anchor (`kSubW`).
; Returns `(aL, aR, kBr5)` so astral sparkle rate breathes organically.
; -----------------------------------------------------------------------------
opcode ElemArcaneBed(kAmp:k, kTurb:k, kPit:k, kBrt:k, kWh:k, kMotion:k, kSubW:k):(a, a, k)
  aN1 noise 1, 0
  aN2 noise 1, 0

  kOrbS1, kOrbS2, kOrbS3, kOrbC2 ElemOrbitField kTurb, kMotion
  kSlowL rspline 0.22, 1.0, 0.22 + 0.55 * kTurb, 0.85 + 2.1 * kTurb
  kSlowL = limit(kSlowL, 0.05, 1.0)

  kF0    = limit(138 * kPit, 48, 520)
  kVib1  rspline -0.010, 0.010, 0.25, 0.9 + 2.2 * kTurb
  kVib2  rspline -0.012, 0.012, 0.30, 1.1 + 2.2 * kTurb
  kVib3  rspline -0.009, 0.009, 0.22, 0.8 + 1.8 * kTurb

  kBr1   rspline 0.20, 1.0, 0.09 + 0.22 * kTurb, 0.28 + 0.65 * kTurb
  kBr2   rspline 0.05, 1.0, 0.11 + 0.26 * kTurb, 0.34 + 0.72 * kTurb
  kBr3   rspline 0.05, 1.0, 0.13 + 0.28 * kTurb, 0.38 + 0.78 * kTurb
  kBr4   rspline 0.02, 1.0, 0.15 + 0.32 * kTurb, 0.44 + 0.85 * kTurb
  kBr5   rspline 0.02, 1.0, 0.12 + 0.30 * kTurb, 0.36 + 0.80 * kTurb
  kBr1   = limit(kBr1, 0.0, 1.0)
  kBr2   = limit(kBr2, 0.0, 1.0)
  kBr3   = limit(kBr3, 0.0, 1.0)
  kBr4   = limit(kBr4, 0.0, 1.0)
  kBr5   = limit(kBr5, 0.0, 1.0)

  ; Harmonic palette morphs with brightness: Void tritone -> Choir 5th -> Healing Maj9
  kThird     = (kBrt < 0.35 ? 1.189 : 1.260)
  kFifth     = (kBrt < 0.25 ? 1.414 : 1.498)
  kTop       = (kBrt > 0.65 ? 1.888 : 2.248)
  kVoidPh    phasor 0.18 + 0.25 * kTurb
  kVoidPulse = (kBrt < 0.30 ? (0.30 + 0.70 * (limit(0.5 + 0.5 * sin(6.2831853 * kVoidPh), 0.0, 1.0) ^ 1.8)) : 1.0)

  aSub  poscil 0.28 * limit(kSubW, 0, 1) * (0.45 + 0.55 * kBr1) * kVoidPulse, limit(kF0 * 0.5, 28, 260)
  aH1   poscil 0.34 * (0.35 + 0.65 * kBr1) * kVoidPulse, kF0 * (1 + kVib1 * (0.2 + 0.8 * kTurb))
  aH2   poscil 0.26 * kBr2 * (0.08 + 0.92 * kWh), kF0 * kFifth * (1 + kVib2)
  aH3   poscil 0.22 * kBr3 * (0.06 + 0.94 * kWh), kF0 * 2.004 * (1 + kVib3)
  aH4   poscil 0.20 * kBr4 * kBrt * (0.15 + 0.85 * kWh), kF0 * kThird * 2.0 * (1 - kVib1)
  aH5   poscil 0.16 * kBr5 * (0.10 + 0.90 * kWh) * kBrt, kF0 * kTop * (1 - kVib2)

  ; Evolving stereo vowel-choir formants ("Uuu <-> Ooo <-> Aaa")
  kChoirAmt = limit((kWh - 0.35) * 1.54, 0, 1) * (0.35 + 0.65 * kBr2)
  aSaw1     vco2 0.22 * kChoirAmt, kF0 * (1 + kVib1)
  aSaw2     vco2 0.18 * kChoirAmt, kF0 * kFifth * (1 + kVib2)
  aSaw3     vco2 0.14 * kChoirAmt, kF0 * 2.003 * (1 - kVib3)
  aChSrc    = aSaw1 + aSaw2 + aSaw3
  kVowel    rspline 0.0, 1.0, 0.12 + 0.22 * kTurb, 0.35 + 0.65 * kTurb
  kVowel    = limit(kVowel, 0.0, 1.0)
  kForm1    = limit(290 + 440 * kVowel + 180 * kBrt, 240, 1150)
  kForm2    = limit(760 + 1350 * kVowel + 320 * kBrt, 620, 3100)
  aVoxL     = butterbp(aChSrc, kForm1, kForm1 * 0.22) * 1.45 + butterbp(aChSrc, kForm2, kForm2 * 0.20) * 0.95
  aVoxR     = butterbp(aChSrc, kForm1 * 1.05, kForm1 * 0.22) * 1.25 + butterbp(aChSrc, kForm2 * 0.95, kForm2 * 0.20) * 1.10

  kPadGain  = 0.06 + 0.94 * (kWh ^ 0.90)
  kPanDepth = 0.22 + 0.22 * limit(kMotion, 0, 1)
  kAP1      = limit(0.5 + kPanDepth * kOrbS1, 0.08, 0.92)
  kAP2      = limit(0.5 + kPanDepth * kOrbS2, 0.08, 0.92)
  aChL      = (aSub + aH1 + aH2 * sqrt(1 - kAP1) * 1.15 + aH3 * sqrt(kAP1) * 0.95 + aH4 * sqrt(1 - kAP2) * 1.20 + aH5 * sqrt(kAP2) * 0.95) * kPadGain
  aChR      = (aSub + aH1 + aH2 * sqrt(kAP1)     * 1.15 + aH3 * sqrt(1 - kAP1) * 0.95 + aH4 * sqrt(kAP2) * 1.20 + aH5 * sqrt(1 - kAP2) * 0.95) * kPadGain
  kCutA     = limit(220 + 3000 * kBrt * (0.45 + 0.55 * kBr3) + 650 * kSlowL * kTurb, 160, sr * 0.36)
  aChL      moogladder aChL, kCutA, 0.14 + 0.40 * kWh
  aChR      moogladder aChR, kCutA * 1.08, 0.14 + 0.40 * kWh

  kAirAmt   = (kTurb * kTurb) * (0.20 + 0.80 * kBrt) * kBr4
  aVAirL    butterbp aN1 * 0.14 * kAirAmt, limit(1200 + 2200 * kBrt, 500, 6200), 1200
  aVAirR    butterbp aN2 * 0.14 * kAirAmt, limit(1320 + 2200 * kBrt, 500, 6200), 1200

  iChordWeight = 1.15
  iVoiceWeight = 0.95
  iDrive       = 1.12
  iOutputTrim  = 0.58
  aOutL = tanh((aChL * iChordWeight + aVoxL * iVoiceWeight + aVAirL) * iDrive) * iOutputTrim * kAmp
  aOutR = tanh((aChR * iChordWeight + aVoxR * iVoiceWeight + aVAirR) * iDrive) * iOutputTrim * kAmp
  xout(aOutL, aOutR, kBr5)
endop

; Arcane multi-timbre evolving particle (Astral Swell / Rune Bell / Stereo Arpeggio)
opcode ElemArcaneParticleVoice(iAmpIn:i, iPit:i, iBrt:i, iTurb:i, iWh:i):(a, a, i)
  iAmp  = iAmpIn * random:i(0.30, 0.95)
  iPan0 random 0.06, 0.94
  iPan1 = limit(iPan0 + random:i(-0.62, 0.62), 0.05, 0.95)

  if iBrt < 0.30 then
    iScale[] fillarray 0.5, 0.595, 0.707, 0.75, 1.0, 1.189, 1.414, 1.5, 1.782, 2.0
    iIdx = int(random:i(0, 9.99))
    iF   = limit(340 * iScale[iIdx] * iPit, 110, sr * 0.34)
  elseif iBrt > 0.70 then
    iScale[] fillarray 0.75, 1.0, 1.125, 1.260, 1.5, 1.682, 1.888, 2.0, 2.25, 2.52, 3.0
    iIdx = int(random:i(0, 10.99))
    iF   = limit(440 * iScale[iIdx] * iPit, 180, sr * 0.38)
  else
    iScale[] fillarray 0.5, 0.75, 1.0, 1.125, 1.25, 1.5, 1.667, 2.0, 2.25, 2.5, 3.0
    iIdx = int(random:i(0, 10.99))
    iF   = limit(414 * iScale[iIdx] * iPit, 150, sr * 0.36)
  endif

  iVariant random 0, 1
  aSig = 0
  iDur = 0.65

  if iVariant < (0.15 + 0.75 * iWh) then
    iDur   = random:i(0.90, 1.70) * (0.65 + 0.95 * iWh)
    iAtk   = iDur * random:i(0.22, 0.42)
    if iBrt < 0.30 then
      iGlide = iF * random:i(0.76, 0.92)
    elseif iBrt > 0.70 then
      iGlide = iF * random:i(1.06, 1.26)
    else
      iGlide = iF * (random:i(0, 1) > 0.5 ? random:i(1.015, 1.06) : random:i(0.94, 0.985))
    endif
    kFrq   expseg iF, iDur, limit(iGlide, 90, sr * 0.38)
    kVib   lfo 0.009 * (0.4 + iTurb), random:i(3.0, 6.2)
    aEnv   expseg 0.001, iAtk, 1.0, max(0.18, iDur - iAtk), 0.001
    aClick linseg 0, 0.008, 1, max(0.02, iDur - 0.048), 1, 0.040, 0
    aEnv   *= aClick
    aS1    poscil aEnv * iAmp * 0.26, kFrq * (1 + kVib)
    aS2    poscil aEnv * iAmp * 0.13, min(kFrq * 1.498 * (1 - kVib), sr * 0.40)
    aS3    poscil aEnv * iAmp * 0.08 * iBrt, min(kFrq * 2.004 * (1 + kVib), sr * 0.42)
    aSig   = aS1 + aS2 + aS3
  elseif iVariant < (0.55 + 0.30 * iWh) then
    iDur = random:i(0.26, 0.82) * (0.70 + 0.75 * iWh)
    aEx  mpulse iAmp * 0.68, 0
    iOvt = (iWh < 0.35 ? 2.756 : 2.006)
    aCh1 mode aEx, iF, random:i(65, 145)
    aCh2 mode aEx * 0.48, min(iF * iOvt, sr * 0.41), random:i(75, 165)
    aEnv linseg 0, 0.003, 1, max(0.02, iDur * 0.72), 0.35, max(0.02, iDur * 0.28 - 0.003), 0
    aSig = (aCh1 + aCh2) * aEnv * 0.68
  else
    iDur  = random:i(0.36, 0.92) * (0.75 + 0.55 * iWh)
    iDly2 random 0.038, 0.105
    iDly3 = iDly2 + random:i(0.042, 0.115)
    iF2   = min(iF * 1.260, sr * 0.38)
    iF3   = min(iF * 1.498, sr * 0.40)
    aEx1  mpulse iAmp * 0.56, 0
    aEx2  delay aEx1 * 0.82, iDly2
    aEx3  delay aEx1 * 0.65, iDly3
    aC1   mode aEx1, iF,  random:i(60, 125)
    aC2   mode aEx2, iF2, random:i(70, 135)
    aC3   mode aEx3, iF3, random:i(80, 150)
    aEnv  linseg 0, 0.003, 1, max(0.02, iDur * 0.74), 0.35, max(0.02, iDur * 0.26 - 0.003), 0
    aSig  = (aC1 + aC2 + aC3) * aEnv * 0.70
  endif

  kPan   line iPan0, iDur, iPan1
  aL, aR pan2 aSig, kPan
  xout(aL, aR, iDur)
endop

opcode ElemArcaneSurge(iStr:i, iPit:i):(a, a, i)
  ; Arcane Surge: resonant chord sweep + airy harmonic shimmer
  iDur = 0.82
  kEnv expseg 0.01, 0.04, 1.0, 0.78, 0.002
  iF0  = limit(276 * iPit, 110, 880)
  kSw  expseg iF0 * 0.85, 0.09, iF0 * 1.25, 0.73, iF0
  aA1  poscil kEnv * 0.34, kSw
  aA2  poscil kEnv * 0.26, kSw * 1.498
  aA3  poscil kEnv * 0.20, kSw * 2.004
  ; [Design] Swapping near and far weights between channels sets the stereo width.
  iNearWeight = 0.95
  iFarWeight  = 0.60
  iDrive      = 1.25
  iOutputTrim = 0.66
  aL   = tanh((aA1 + aA2 * iNearWeight + aA3 * iFarWeight) * iStr * iDrive) * iOutputTrim
  aR   = tanh((aA1 + aA2 * iFarWeight + aA3 * iNearWeight) * iStr * iDrive) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemArcaneBurst(aN1:a, iStr:i, iPit:i, iBrt:i, iAir:i):(a, a, i)
  ; Brightness selects an inward pull and low impact below 0.35, a rising chord otherwise.
  iDur = 1.60
  iF0  = limit(196 * iPit, 75, 620)
  iDarkThreshold = 0.35
  if iBrt < iDarkThreshold then
    iSucT = 0.078
    iDetT = iDur - iSucT
    aSucE linseg 0.02, iSucT * 0.82, 0.95, iSucT * 0.18, 0.0, iDetT, 0.0
    kSucF expseg max(85, iF0 * 2.2), iSucT, 34, iDetT, 28
    aSucB butterbp aN1, limit(kSucF * 4.0, 180, 3200), 420
    aSuc  = (poscil(0.55, kSucF) + aSucB * 0.65) * aSucE
    aDetE linseg 0, iSucT + 0.014, 0, 0.006, 1.0, iDetT * 0.26, 0.52, iDetT * 0.72, 0.001
    aDetF expseg limit(iF0 * 1.4, 90, 260), iSucT + 0.014, limit(iF0 * 1.4, 90, 260), 0.07, 40, max(0.1, iDetT - 0.084), 24
    aSubD = tanh(poscil(aDetE * 1.1, aDetF) * 1.8) * 0.80
    aV2   poscil aDetE * 0.34, aDetF * 1.414
    aV3   poscil aDetE * 0.24, aDetF * 2.004
    iPullWeight = 0.85
    iDarkDrive  = 1.25
    iDarkTrim   = 0.84
    aL    = tanh((aSuc * iPullWeight + aSubD + aV2 * 0.95 + aV3 * 0.55) * iStr * iDarkDrive) * iDarkTrim
    aR    = tanh((aSuc * iPullWeight + aSubD + aV2 * 0.55 + aV3 * 0.95) * iStr * iDarkDrive) * iDarkTrim
  else
    kEnv  expseg 0.01, 0.055, 1.0, 0.35, 0.58, 1.195, 0.001
    kSw   expseg iF0 * 1.6, 0.09, iF0 * 1.0, 1.51, iF0 * 0.75
    aV1   poscil kEnv * 0.42, kSw
    aV2   poscil kEnv * 0.30, kSw * 1.498
    aV3   poscil kEnv * 0.24, kSw * 2.004
    aV4   poscil (kEnv ^ 1.4) * 0.18, kSw * 2.52
    aW1, aW2 AirDeparture aN1, iDur, 0.014, limit(3800 * iPit, 1400, sr * 0.39), 0.24, 3.2, 7.5, 0.04, 0.85, 0.40 * iAir, 0.36, 0.64, 1.8
    iAirWeight   = 0.85
    iBrightDrive = 1.35
    iBrightTrim  = 0.80
    aL    = tanh((aV1 + aV2 * 0.95 + aV3 * 0.55 + aV4 * 0.8 + aW1 * iAirWeight) * iStr * iBrightDrive) * iBrightTrim
    aR    = tanh((aV1 + aV2 * 0.55 + aV3 * 0.95 + aV4 * 0.6 + aW2 * iAirWeight) * iStr * iBrightDrive) * iBrightTrim
  endif
  xout(aL, aR, iDur)
endop

opcode ElemArcaneFlight(iPit:i, iOpen:i, iBrt:i, iDet:i, iWh:i, kGust:k, kSweep:k):a
  ; Arcane: the aura's void tritone or choir fifth, vowel and chimes.
  iRoot = max(48, 138 * iPit)
  iRatio = (iBrt < 0.25 ? 1.414 : 1.498)
  aRoot poscil 0.14, iRoot * kSweep
  aFifth poscil 0.12 * iWh, iRoot * iRatio
  aChoir vco2 0.22 * iWh, iRoot
  aVowel butterbp aChoir, 290 + 440 * kGust + 180 * iOpen, 180
  aSpark dust2 1, 6 + 30 * iDet
  aChime mode aSpark, iRoot * (iBrt > 0.65 ? 8 : 6), 110
  aBody = (aRoot + aFifth) * (0.36 + 0.56 * iWh) + aVowel + aChime * iDet * 0.48
  xout(aBody)
endop

#endif
