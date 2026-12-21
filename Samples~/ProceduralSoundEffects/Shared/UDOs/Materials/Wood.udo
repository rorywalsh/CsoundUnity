; SPDX-License-Identifier: MIT
; Wood (material 1). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_WOOD_UDO
#define CSU_MATERIALS_WOOD_UDO ##

#ifndef CSU_CORE_MODAL_UDO
#include "../Core/Modal.udo"
#endif
#ifndef CSU_CORE_EXCITER_UDO
#include "../Core/Exciter.udo"
#endif
#ifndef CSU_CORE_FRACTUREPROFILE_UDO
#include "../Core/FractureProfile.udo"
#endif

; Relative to the lowest bending mode of a hollow wooden panel.
opcode WoodRatios, i[], 0
  iRatios[] fillarray 1, 1.404, 2.653, 4.160, 4.194, 5.478, 6.968, 8.816, 9.330, 10.785, 12.155, 13.439, 15.236, 19.858
  xout iRatios
endop

; =============================================================================
; WOOD (Hollow panel / crate / solid wood block)
; =============================================================================
; Algorithmic choices:
;   - [Design] Uses a bank of 14 modes tuned for a wooden panel
;     (mode 4 is a brief broadband thump capped at 18 ms so longer ring times
;     sustain the panel without turning the initial thump into a pitched hum).
;   - [Design] The 1.35 kHz corner and exponent 1.9 soften upper modes so a 58 Hz hollow door/crate stays
;     warm and resonant while a small 142 Hz wood block loses tin-can high ring.
;   - Strong corner clamping (`ClampedPosWeight` 0.13..0.57 + 0.44..1.0 decay)
;     makes hitting a crate corner noticeably drier, quieter and stiffer than
;     hitting the free center of a face.
; =============================================================================
opcode WoodImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[] WoodRatios
  iRelDec[] fillarray 1.220, 1.410, 1.360, 1.060, 0.058, 0.690, 0.900, 0.720, 1.260, 0.580, 0.300, 0.269, 0.440, 1.260
  iW[]      fillarray 0.016, 0.058, 0.064, 0.075, 1.300, 0.730, 0.063, 0.055, 0.205, 0.095, 0.084, 0.760, 0.065, 0.153
  iPh[]     fillarray 0.466, 0.219, 0.165, -0.359, -0.281, 0.076, -0.473, 0.354, 0.097, -0.393, -0.171, -0.011, 0.407, -0.259

  iCount     = lenarray(iRatios)
  iFreq[]    init iCount
  iDecay[]   init iCount
  iLevel[]   init iCount
  iAreaRatio = max(0, iArea)

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.44 + 0.56 * (iPosC ^ 0.75)
  iEffBright = limit(iBright + 0.16 * (1 - iPosC), 0, 1)

  ; Brief warm fibrous micro-grain injected into the modal drive (<8 ms).
  aRough ContactRoughness aDrive, iGrain, 0.0004, 0.003 + 0.005 * iGrain, \
                          500, limit(2000 + 2400 * iEffBright, 1400, 4800), 0.9
  aExcite = aDrive + aRough

  iFibreCornerHz     = 1350
  iBroadContactBoost = 28
  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    iFiberDamp   = 1 / (1 + (iF / iFibreCornerHz) ^ 1.9)
    if iMode == 4 then
      iDecay[iMode] = min(0.018, iDecay60 * iRelDec[iMode] * iPosDamp)
    else
      iDecay[iMode] = max(0.005, iDecay60 * iRelDec[iMode] * iFiberDamp * iPosDamp)
    endif
    iShape    ClampedPosWeight iRatio, iPosC, 0.13, 0.57, 0.18
    iCoverage ContactAreaWeight iRatio, iAreaRatio
    ; Broad contacts couple strongly into low bending modes of a wood panel.
    iLoad = 1 + iBroadContactBoost * (iAreaRatio ^ 2) / (iRatio ^ 2)
    iTilt = (iRatio / 5.5) ^ (1.2 * (iEffBright - 0.26))
    iLevel[iMode] = iW[iMode] * iShape * iCoverage * iLoad * iTilt
  od

  xout(DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPh))
endop

; Fragment ratios are independent of the intact body tuning.
opcode WoodShardRatios():i[]
  iR[] fillarray 1, 1.41, 1.73, 2.00, 2.24, 2.65, 3.00, 3.32
  xout(iR)
endop

; Wood: fibrous grain split + 6-9 crack cascade + tumbling wood chunks
opcode WoodFractureProfile():FractureMaterial
  iP:FractureMaterial init 210.0,  7.5e-7, 30.0, 1.10, 0.55, 0.22, \
                           300.0,  12.00, 0.55, 0.40, 0, 0.0, \
                           1.00, 1.00, 0.00, 1.00, 1.00
  xout(iP)
endop

; -----------------------------------------------------------------------------
; FractureWoodCrack
; A bipolar impulse excites a short splinter crack.
; -----------------------------------------------------------------------------
opcode FractureWoodCrack(iFreq:i, iAmp:i, iStiff:i):a
  aN1    noise 1, 0
  aN2    noise 1, 0
  aImp, aBip BipImpulse 2.6, 0.00028, 0.80

  aEsnp  expseg 1, 0.00028, 0.70, 0.0026, 0.035, 0.0085, 0.0005
  iFsnp  = limit(iFreq * random:i(4.8, 7.2) * iStiff, 950, 5600)
  aSnap  butterbp (aN1 * aEsnp + aBip * 0.78), iFsnp, iFsnp * 1.05
  aCrisp butterhp aN2 * aEsnp, limit(iFsnp * 1.15, 2200, 5600)
  aCrisp butterlp aCrisp, min(9800, sr * 0.40)

  aEthd  expseg 1, 0.0012, 0.42, 0.009, 0.001
  aW1    mode (aImp * 0.90 + aN1 * aEthd * 0.55), limit(iFreq * random:i(0.88, 1.18), 130, 820), 2.5

  iSnapWeight = 2.50
  iEdgeWeight = 1.55
  iBodyWeight = 0.92
  iDrive      = 2.10
  iOutputTrim = 0.88
  xout(tanh((aSnap * iSnapWeight + aCrisp * iEdgeWeight + aW1 * iBodyWeight) * iAmp * iDrive) * iOutputTrim)
endop

; -----------------------------------------------------------------------------
; FractureWoodSplit
; A creak and a sequence of fibre tears follow the splitting plank.
; Combines:
;   - Stick-slip micro-fracture impulse stream (`dust` + dual `rspline` clumping)
;     with realistic tension build-up and abrupt yield release at separation.
;   - 3 resonant woody skreeek modes + 2 plank-body modes anchored to `iBaseF`.
;   - Stereo fibrous laceration (`noise` + Csound 7 native `sandpaper` PhISM)
;     gated by the stick-slip envelope so tearing sounds organic, never static.
; Parameters:
;   iBaseF     : intact wood fundamental (Hz) — anchors deep crate vs crisp stick
;   iBright    : brightness/splinter sharpness (0.1..1.6)
;   iAmp       : overall output amplitude
;   iSplitDur  : skreeek duration in seconds (0.06..0.65 s — short snap vs long rip)
;   iIntensity : skreeek loudness & bite (0.25..2.2, 1.0 = nominal)
;   iNoisiness : fibrous noise & sandpaper laceration balance (0.1..2.0, 1.0 = nominal)
;   iCreakDen  : stick-slip micro-crick rate/density (0.25..2.4, 1.0 = nominal)
;   iHard      : wood dryness/stiffness (0.2..1.0) — higher = sharper resonant bite
; -----------------------------------------------------------------------------
opcode FractureWoodSplit(iBaseF:i, iBright:i, iAmp:i, iSplitDur:i, iIntensity:i, iNoisiness:i, iCreakDen:i, iHard:i):(a, a)
  iFref    = limit(iBaseF, 55, 1100)
  iDur     = limit(iSplitDur, 0.055, 0.55)
  iInt     = limit(iIntensity, 0.20, 2.40)
  iNoise   = limit(iNoisiness, 0.05, 2.20)
  iDen     = limit(iCreakDen, 0.20, 2.50)
  iHrd     = limit(iHard, 0.20, 1.00)
  iBri     = limit(iBright, 0.10, 1.80)

  ; Keep the fibre noise in a narrow range as plank size changes. The low knock
  ; follows the board pitch, while the tear band shifts by only 0.82 to 1.28 times.
  iFibreMul = limit((iFref / 220.0) ^ 0.18, 0.80, 1.30)
  iBriMul   = 0.78 + 0.44 * iBri

  ; The rate of fibre breaks falls as the split opens.
  kProg    linseg 0, iDur, 1, 0.04, 1
  kRateExp expseg 420 * iDen, iDur * 0.35, 180 * iDen, iDur * 0.65, 34 * iDen, 0.04, 16
  kBurstA  rspline -0.35, 1.85, 11, 27
  kBurstB  rspline  0.15, 1.55, 21, 46
  kBurst   = kBurstA * kBurstB
  kBurst   = (kBurst == kBurst ? limit(kBurst, 0.0, 2.1) : 1)

  kEnv     expseg 0.25, 0.004, 1.0, iDur * 0.32, 0.82, iDur * 0.48, 0.26, iDur * 0.20, 0.03, 0.04, 0.001

  aFibImpL dust 1, limit(kRateExp * kBurst, 12, 950)
  aFibImpR dust 1, limit(kRateExp * kBurst * 1.07, 12, 950)
  aFibImp  = (aFibImpL + aFibImpR) * 0.60
  aFibEnvL = limit(tone(aFibImpL, 380) * 16, 0, 2.2)
  aFibEnvR = limit(tone(aFibImpR, 380) * 16, 0, 2.2)

  ; Crisp, unmistakable tearing wood-fibre modes (1.15-4.6 kHz) + bright high splinter edge (>2.7 kHz).
  kFsk     = limit((1320 + 1850 * (kProg ^ 0.72) + 340 * (kBurst - 0.70)) * iFibreMul * iBriMul, 980, min(4600, sr * 0.36))
  iQ1      = 6.4 + 2.4 * iHrd
  iQ2      = 7.8 + 2.4 * iHrd
  aSk1L    mode aFibImpL * 1.35, kFsk,                                           iQ1
  aSk1R    mode aFibImpR * 1.35, limit(kFsk * 1.03, 1020, min(4800, sr * 0.36)), iQ1
  aSk2L    mode aFibImpL * 1.05, limit(kFsk * 1.62, 1650, min(6800, sr * 0.38)), iQ2
  aSk2R    mode aFibImpR * 1.05, limit(kFsk * 1.68, 1720, min(7000, sr * 0.38)), iQ2

  ; The lower knock follows the pitch of the plank.
  aBodyW   mode aFibImp * 0.95, limit(iFref * random:i(1.30, 1.75), 105, 860), 3.2

  aN1        noise 1, 0
  aN2        noise 1, 0
  aSplinterL butterbp aN1 * aFibEnvL, kFsk * 1.18, kFsk * 0.90
  aSplinterR butterbp aN2 * aFibEnvR, kFsk * 1.30, kFsk * 0.95
  aHiEdgeL   butterhp aN1 * aFibEnvL, limit(2500 / max(iBriMul, 0.7), 1800, 3400)
  aHiEdgeR   butterhp aN2 * aFibEnvR, limit(2800 / max(iBriMul, 0.7), 2000, 3800)
  aHiEdgeL   butterlp aHiEdgeL, min(9800, sr * 0.40)
  aHiEdgeR   butterlp aHiEdgeR, min(9800, sr * 0.40)

  iBriMix  = 0.45 + 0.70 * iBri
  aToneL   = aBodyW * 0.55 + aSk1L * 0.95 + aSk2L * 0.82
  aToneR   = aBodyW * 0.55 + aSk1R * 0.95 + aSk2R * 0.82
  aNoiseL  = (aSplinterL * 1.35 + aHiEdgeL * (0.78 * iBriMix)) * iNoise
  aNoiseR  = (aSplinterR * 1.35 + aHiEdgeR * (0.78 * iBriMix)) * iNoise

  aFade    linseg 1, max(0.03, iDur + 0.015), 1, 0.025, 0
  iTearDrive  = 1.55
  iOutputTrim = 0.85
  aSkL     = tanh((aToneL + aNoiseL) * kEnv * iAmp * (iTearDrive * iInt)) * iOutputTrim * aFade
  aSkR     = tanh((aToneR + aNoiseR) * kEnv * iAmp * (iTearDrive * iInt)) * iOutputTrim * aFade
  xout(aSkL, aSkR)
endop

#endif
