; SPDX-License-Identifier: MIT
; Ice (material 11). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_ICE_UDO
#define CSU_MATERIALS_ICE_UDO ##

#ifndef CSU_CORE_MODAL_UDO
#include "../Core/Modal.udo"
#endif
#ifndef CSU_CORE_EXCITER_UDO
#include "../Core/Exciter.udo"
#endif
#ifndef CSU_CORE_FRACTUREPROFILE_UDO
#include "../Core/FractureProfile.udo"
#endif

; =============================================================================
; ICE (Ice slab / icicle / frozen shield)
; =============================================================================
; Algorithmic choices:
;   - Sits acoustically between Glass and Stone: 18 cold crystalline modes
;     (1x..26.5x) with subtle upper beating clusters (4.82/4.96, 8.90/9.12) and
;     faster internal damping (`iRatio^0.58`, T60 ~ 0.09-0.18 s) than glass.
;   - Signature frozen "crick-crack" micro-fracture layer: sparse, ultra-sharp
;     high-frequency crackle impulses (2.5-12 kHz) decaying over 15-50 ms,
;     proportional to impact strength (`aDrive`) and surface grain (`iGrain`).
; =============================================================================
opcode IceImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[]  fillarray 1.00, 1.62, 2.38, 3.19, 4.05, 4.82, 4.96, 6.18, \
                       7.45, 8.90, 9.12, 10.85, 12.90, 15.20, 17.85, 20.60, \
                       23.40, 26.50
  iWeights[] fillarray 0.30, 0.42, 0.56, 0.68, 0.74, 1.05, 0.96, 0.72, \
                       0.66, 0.92, 0.85, 0.58, 0.52, 0.46, 0.42, 0.36, \
                       0.30, 0.24
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.62 + 0.38 * (iPosC ^ 0.75)
  iEffBright = limit(iBright + 0.10 * (1 - iPosC), 0, 1)

  ; Cold crisp contact tick into the crystalline modal bank.
  aTick ContactRoughness aDrive, iGrain, 0.00014, 0.0022 + 0.0030 * iGrain, \
                         2600, min(sr * 0.43, 9500 + 6000 * iEffBright), 1.8
  aExcite = aDrive + aTick

  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    iD = max(0.007, iDecay60 * iPosDamp / (iRatio ^ 0.58))
    iDecay[iMode] = iD

    iEnergyNorm = (iDecay60 * iPosDamp / iD) ^ 0.45
    iShape      ClampedPosWeight iRatio, iPosC, 0.35, 0.80, 0.18
    iCoverage   ContactAreaWeight iRatio, iArea
    iTilt       = (iRatio / 5.0) ^ (-0.12 + 1.05 * (iEffBright - 0.5))

    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iEnergyNorm * iTilt
    iPhase[iMode] = frac(iMode * 0.573 + 0.13)
  od
  ; [Design] Balance the ringing bank here. iCrackleTrim sets the separate high-frequency ticks.
  iCrystalTrim = 0.16
  aCrystal = DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPhase) * iCrystalTrim

  ; Brittle micro-fracture crackle using native `dust2` with decaying crack density:
  ; rapid initial stress release tapering to sparse cold crystal ticks over ~25-55 ms.
  aCrackle init 0
  if iGrain > 0 then
    aDriveAbs  = abs(aDrive) * (sr / 48000)
    aCrackEnv  follow2 aDriveAbs, 0.00025, limit(iDecay60 * 0.28, 0.012, 0.055)
    kCrackEnv  = downsamp(aCrackEnv)
    kCrackDens = 25 + (180 + 280 * iGrain) * tanh(kCrackEnv * 45)
    aSnaps     dust2 kCrackEnv, kCrackDens
    aSnapHp    butterhp aSnaps, 2400
    aSnapBp    butterlp aSnapHp, min(sr * 0.43, 8500 + 6000 * iEffBright)
    iCrackleTrim = 4.4
    aCrackle   = aSnapBp * (iGrain * iCrackleTrim * sqrt(sr / 48000))
  endif

  xout(aCrystal + aCrackle)
endop

; Ratios for the four-mode shard bank.
opcode IceShardRatios():i[]
  iR[] fillarray 1, 1.38, 2.86, 4.62, 7.15, 10.40, 14.20, 19.80
  xout(iR)
endop

; Ice fracture combines pressure cracks, a granular crunch and falling chunks.
opcode IceFractureProfile():FractureMaterial
  iP:FractureMaterial init 145.0,  2.8e-7, 24.0, 1.45, 0.76, 0.68, \
                           115.0,  14.00, 0.68, 0.44, 0, 0.0, \
                           1.00, 1.00, 0.00, 1.00, 1.15
  xout(iP)
endop

; -----------------------------------------------------------------------------
; FractureIceCrack
; Size-aware physical ice fracture powered by Csound 7's native Perry Cook PhISM
; `crunch` opcode + crisp crystalline cleavage snaps:
;   - Small ice (`iBaseF >= 550 Hz`: Ice Cube, Icicle, Shard): sharp dry cold
;     crystalline snaps (1.5-5.6 kHz) + tight high-density `crunch` burst.
;   - Heavy ice (`iBaseF < 550 Hz`: Ice Slab, Glacier Block): unmistakable tense
;     frozen-lake internal stress cleavage ("KRRK-KROK" damped downward stress
;     drop + multi-crack cascade) + rich stereo `crunch` cascade.
; The two-argument form of crunch uses its default damping.
; Returns `(aL, aR, iDur)`.
; -----------------------------------------------------------------------------
opcode FractureIceCrack(iBaseF:i, iSize:i, iAmp:i, iBright:i):(a, a, i)
  ; Use pitch as a proxy for size when choosing between a slab and a small piece.
  iSlabThresholdHz = 550
  iIsHeavy = (iBaseF < iSlabThresholdHz ? 1 : 0)
  iDur     = (iIsHeavy == 1 ? limit(0.32 + 0.18 * iSize, 0.30, 0.54) : limit(0.16 + 0.08 * iSize, 0.16, 0.28))

  ; 1. Propagating cleavage impulses (3 crisp snaps for small cubes/icicles;
  ;    5 staggered heavy fracture cracks across ~150 ms for thick slabs/glaciers).
  aI0, aB0 BipImpulse 3.0, 0.00024, 0.88
  iD1 random 0.011, 0.026
  iD2 = iD1 + random:i(0.018, 0.042)
  iD3 = iD2 + random:i(0.024, 0.056)
  iD4 = iD3 + random:i(0.028, 0.062)
  aB1 delay aB0 * random:i(0.62, 0.90), iD1
  aB2 delay aB0 * random:i(0.45, 0.78), iD2
  aB3 delay aB0 * random:i(0.35, 0.65), iD3
  aB4 delay aB0 * random:i(0.24, 0.48), iD4

  if iIsHeavy == 1 then
    aCrackL = aB0 + aB1 * 0.92 + aB2 * 0.58 + aB3 * 0.88 + aB4 * 0.45
    aCrackR = aB0 * 0.88 + aB1 * 0.62 + aB2 * 0.95 + aB3 * 0.50 + aB4 * 0.82
  else
    aCrackL = aB0 + aB1 * 0.80 + aB2 * 0.35
    aCrackR = aB0 * 0.85 + aB1 * 0.55 + aB2 * 0.65
  endif

  ; 2. Heavy slabs use low, broad resonances and brief cracks across several bands.
  ;    Small pieces use narrower resonances for a sharper, pitched snap.
  if iIsHeavy == 1 then
    aNshk    noise 1, 0
    aNshk2   noise 1, 0
    aEshk    expseg 1, 0.003, 0.55, 0.022, 0.02, 0.055, 0.0005
    aThump   butterlp aNshk * aEshk, limit(iBaseF * 1.35, 130, 290)
    ; Solid frozen mineral weight (static low-Q modes, never bell-like or synth-swept).
    iFh1     = limit(iBaseF * random:i(1.15, 1.45), 210, 460)
    iFh2     = limit(iBaseF * random:i(2.55, 3.20), 520, 1180)
    aBodyL   = aThump * 1.05 + mode(aCrackL, iFh1, 3.8) * 0.65 + mode(aCrackL, iFh2, 4.8) * 0.52
    aBodyR   = aThump * 1.05 + mode(aCrackR, iFh1 * 1.04, 3.8) * 0.65 + mode(aCrackR, iFh2 * 0.96, 4.8) * 0.52

    ; Short bursts through fixed filters represent spreading fissures.
    kFissE   expseg 0.35, 0.006, 1.0, iDur * 0.35, 0.65, max(0.05, iDur * 0.65), 0.001
    kFissR   expseg 210, iDur * 0.40, 75, max(0.05, iDur * 0.60), 16
    kClump   rspline 0.08, 1.80, 12, 30
    kAmpRnd  randomh 0.20, 1.90, 280
    aFissL   dust kAmpRnd, limit(kFissR * limit(kClump, 0.04, 1.80), 8, 380)
    aFissR   dust kAmpRnd, limit(kFissR * limit(kClump, 0.04, 1.80) * 1.09, 8, 380)
    ; A short envelope separates individual cracks.
    aFEnvL   = limit(tone(aFissL, 950) * 14, 0, 2.2) * kFissE
    aFEnvR   = limit(tone(aFissR, 950) * 14, 0, 2.2) * kFissE
    aCrkMidL butterbp aNshk  * aFEnvL, 2650, 2100
    aCrkMidR butterbp aNshk2 * aFEnvR, 2850, 2100
    aCrkHiL  butterhp aNshk  * aFEnvL, 4200
    aCrkHiR  butterhp aNshk2 * aFEnvR, 4500
    aCrkHiL  butterlp aCrkHiL, min(11500, sr * 0.43)
    aCrkHiR  butterlp aCrkHiR, min(11500, sr * 0.43)

    aBodyL   = aBodyL + aCrkMidL * 1.45 + aCrkHiL * 1.65
    aBodyR   = aBodyR + aCrkMidR * 1.45 + aCrkHiR * 1.65
    iFcleave = limit(2600 + 2400 * iBright, 2200, 5600)
  else
    iFc1     = limit(iBaseF * random:i(1.38, 1.78), 1150, 3800)
    iFc2     = limit(iFc1 * random:i(1.52, 1.92), 1950, min(6800, sr * 0.36))
    aBodyL   = mode(aCrackL, iFc1, 10.5) * 0.72 + mode(aCrackL, iFc2, 12.5) * 0.68
    aBodyR   = mode(aCrackR, iFc1 * 1.045, 10.5) * 0.72 + mode(aCrackR, iFc2 * 0.96, 12.5) * 0.68
    iFcleave = limit(2850 + 2600 * iBright, 2300, 6400)
  endif

  ; Crisp cleavage snap transient coupled to the impulse train (wide crystalline crack).
  aSnapL butterbp aCrackL, iFcleave,        iFcleave * 0.95
  aSnapR butterbp aCrackR, iFcleave * 1.07, iFcleave * 0.95

  ; 3. Subtle stereo Csound 7 native PhISM `crunch` (kept restrained on heavy slabs so
  ;    natural broadband ice fissures lead without metallic/granular synth texture).
  aCrRawL crunch (iIsHeavy == 1 ? 0.95 : 1.05), 0.013
  aCrRawR crunch (iIsHeavy == 1 ? 0.95 : 1.05), 0.017
  kCrEnv  expseg 0.001, 0.0025, 1.0, (iIsHeavy == 1 ? 0.090 : 0.045), 0.42, max(0.06, iDur - 0.10), 0.001
  iCrLo   = 2100
  iCrHi   = min(10800, sr * 0.42)
  aCrL    butterhp aCrRawL * kCrEnv, iCrLo
  aCrR    butterhp aCrRawR * kCrEnv, iCrLo * 1.08
  aCrL    butterlp aCrL, iCrHi
  aCrR    butterlp aCrR, iCrHi
  iCrGain = (iIsHeavy == 1 ? 2.4 : 4.8)

  aFade  linseg 1, max(0.03, iDur - 0.020), 1, 0.020, 0
  iBodyWeight = 1.10
  iSnapWeight = 1.95
  iDrive      = 1.55
  iOutputTrim = 0.88
  aOutL  = tanh((aBodyL * iBodyWeight + aSnapL * iSnapWeight + aCrL * iCrGain) * iAmp * iDrive) * iOutputTrim * aFade
  aOutR  = tanh((aBodyR * iBodyWeight + aSnapR * iSnapWeight + aCrR * iCrGain) * iAmp * iDrive) * iOutputTrim * aFade
  xout(aOutL, aOutR, iDur)
endop

#endif
