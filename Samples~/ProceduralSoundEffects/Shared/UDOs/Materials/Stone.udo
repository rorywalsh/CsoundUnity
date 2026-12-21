; SPDX-License-Identifier: MIT
; Stone (material 3). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_STONE_UDO
#define CSU_MATERIALS_STONE_UDO ##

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
; STONE (Heavy slab / stone block / small pebble)
; =============================================================================
; Algorithmic choices:
;   - 26 dense, strongly inharmonic 3D-solid modes (1x..47.6x) prevent musical
;     woodblock pitches and span 165 Hz..8+ kHz on slabs or 1.1..18 kHz on pebbles.
;   - Constant-Q-like mineral damping (`iDecay60 / iRatio^0.55`) makes upper modes
;     die in 6-22 ms while keeping lowest slab modes tight (zero rubber boom).
;   - `iEnergyNorm = sqrt(iBaseDecay / iD)` compensates DrivenMode's T60 gain drop
;     so 2-12 kHz mineral modes carry the cold dry rocky clack at attack.
;   - High-passed mineral micro-roughness (>1.3 kHz, <8 ms) enters the modal bank
;     so the entire signal passes through the stone's physical resonances.
; =============================================================================
opcode StoneImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[] fillarray 1.00, 1.23, 1.51, 1.84, 2.22, 2.66, 3.14, 3.69, \
                      4.32, 5.04, 5.86, 6.79, 7.84, 9.03, 10.38, 11.92, \
                      13.68, 15.69, 17.98, 20.61, 23.62, 27.08, 31.05, 35.62, \
                      41.10, 47.60
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  aRough ContactRoughness aDrive, iGrain, 0.00018, 0.0025 + 0.0055 * iGrain, \
                          1300, min(sr * 0.42, 7200 + 8000 * iBright), 2.0
  aExcite = aDrive + aRough

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.64 + 0.36 * (iPosC ^ 0.8)
  iEffBright = limit(iBright + 0.08 * (1 - iPosC), 0, 1)

  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    iBaseDec = max(0.007, iDecay60 * iPosDamp / (iRatio ^ 0.55))
    ; Irregular deterministic damping & gain variation mimics heterogeneous rock.
    iDecVar  = 0.80 + 0.40 * abs(cos(iMode * 1.93 + 0.4))
    iLowDamp = (iMode == 0 ? 0.56 : (iMode == 1 ? 0.70 : (iMode == 2 ? 0.85 : 1.0)))
    iD       = max(0.006, iBaseDec * iDecVar * iLowDamp)
    iDecay[iMode] = iD

    iEnergyNorm = sqrt((iDecay60 * iPosDamp) / iD)
    iShape      ClampedPosWeight iRatio, iPosC, 0.34, 0.76, 0.16
    iCoverage   ContactAreaWeight iRatio, iArea
    iTilt       = iRatio ^ (-0.12 + 1.00 * (iEffBright - 0.5))
    iLowW       = (iMode == 0 ? 0.52 : (iMode == 1 ? 0.68 : (iMode == 2 ? 0.84 : 1.0)))
    iModeVar    = 0.66 + 0.68 * abs(sin(iMode * 2.41 + 0.7))

    iLevel[iMode] = iLowW * iModeVar * iShape * iCoverage * iEnergyNorm * iTilt
    ; Golden-ratio phase spacing avoids artificial coherent attack buzz.
    iPhase[iMode] = frac(iMode * 0.618034 + 0.17)
  od

  ; [Design] Match the bank level to the other impact families without retuning individual modes.
  iBankTrim = 0.13
  xout(DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPhase) * iBankTrim)
endop

; Fragment ratios are independent of the intact body tuning.
opcode StoneShardRatios():i[]
  iR[] fillarray 1, 1.27, 1.63, 1.89, 2.21, 2.48, 2.77, 3.09
  xout(iR)
endop

; Stone: deep rock shockwave + heavy low chunks + dense mineral dust
opcode StoneFractureProfile():FractureMaterial
  iP:FractureMaterial init 165.0,  1.8e-7, 14.0, 1.35, 0.72, 0.52, \
                           120.0,  22.00, 0.85, 0.54, 0, 0.0, \
                           1.00, 1.00, 0.00, 1.00, 1.00
  xout(iP)
endop

; -----------------------------------------------------------------------------
; FractureStoneBlast
; Deep rock rupture shockwave (55-260 Hz) + stereo mid-band mineral crunch.
; -----------------------------------------------------------------------------
opcode FractureStoneBlast(iBaseF:i, iAmp:i, iStiff:i):(a, a)
  aN1      noise 1, 0
  aN2      noise 1, 0
  aEsub    expseg 1, 0.005, 0.55, 0.045, 0.02, 0.08, 0.001
  aSub     butterlp aN1 * aEsub, limit(iBaseF * 1.6, 110, 260)
  aSub2    mode mpulse(1.8, 0), limit(iBaseF * random:i(0.75, 1.05), 65, 180), 3.2

  aEcrunch expseg 1, 0.0018, 0.65, 0.018, 0.16, 0.055, 0.001
  aCrL     butterbp aN1 * aEcrunch, limit(iBaseF * 6.5 * iStiff, 650, 2200), 1400
  aCrR     butterbp aN2 * aEcrunch, limit(iBaseF * 7.2 * iStiff, 720, 2400), 1500
  aEhi     expseg 1, 0.0005, 0.35, 0.008, 0.001
  aHiL     butterbp aN1 * aEhi, 3400, 2400
  aHiR     butterbp aN2 * aEhi, 3800, 2400

  iLowWeight       = 1.55
  iResonanceWeight = 0.75
  iEdgeWeight      = 0.75
  iCrackWeight     = 1.15
  iDrive           = 1.45
  iOutputTrim      = 0.78
  aDryL = tanh((aSub * iLowWeight + aSub2 * iResonanceWeight + aCrL * iCrackWeight \
            + aHiL * iEdgeWeight) * iAmp * iDrive) * iOutputTrim
  aDryR = tanh((aSub * iLowWeight + aSub2 * iResonanceWeight + aCrR * iCrackWeight \
            + aHiR * iEdgeWeight) * iAmp * iDrive) * iOutputTrim
  xout(aDryL, aDryR)
endop

#endif
