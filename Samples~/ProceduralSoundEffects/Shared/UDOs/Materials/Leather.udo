; SPDX-License-Identifier: MIT
; Leather (material 5). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_LEATHER_UDO
#define CSU_MATERIALS_LEATHER_UDO ##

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
; LEATHER (Soft leather bag / hide glove / padded strap / book)
; =============================================================================
; Algorithmic choices:
;   - Heavily damped organic fibrous composite (`T60 ~ 25-56 ms`, `iRatio^0.92`):
;     absorbs vibrational energy rapidly without drum-like pitch or rubber bounce.
;   - Brief tactile skin slap (`420..3600 Hz`, ~14 ms) feeds both the damped
;     modal bank and a subtle direct surface layer so hide-on-hide contacts feel
;     tactile rather than muddy.
;   - Combined with low `iHard` (0.24..0.36) in `ImpactBody`, `PairContact`
;     automatically cushions hard strikers (e.g. metal washer -> leather bag)
;     and switches grazing `iSlip` into a warm continuous brush.
; =============================================================================
opcode LeatherImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[]  fillarray 1.00, 1.48, 1.92, 2.45, 3.08, 3.82, 4.65, 5.58, 6.62, 7.80
  iWeights[] fillarray 0.42, 0.88, 1.00, 0.90, 0.78, 0.64, 0.52, 0.40, 0.30, 0.22
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.62 + 0.38 * iPosC
  iEffBright = limit(iBright + 0.12 * (1 - iPosC), 0, 1)

  ; Tactile hide slap: shares one band-limited envelope burst across modal drive & surface.
  aSkin ContactRoughness aDrive, iGrain, 0.0007, 0.008 + 0.012 * iGrain, \
                         420, limit(1600 + 2200 * iEffBright, 1100, 4200), 1.8
  aExcite = aDrive + aSkin
  ; Undo sqrt(48000/sr) to sqrt(sr/48000) for the direct un-resonated surface layer.
  ; [Design] Set the surface slap relative to the low modes. The sample-rate correction is separate.
  iSlapTrim = 3.611
  aSlap   = aSkin * (iSlapTrim * (sr / 48000))

  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    iLowCap = (iMode == 0 ? 0.65 : 1.0)
    iD = max(0.004, iDecay60 * iPosDamp * iLowCap / (iRatio ^ 0.92))
    iDecay[iMode] = iD

    iEnergyNorm = (iDecay60 * iPosDamp / iD) ^ 0.40
    iShape      ClampedPosWeight iRatio, iPosC, 0.40, 0.80, 0.25
    iCoverage   ContactAreaWeight iRatio, iArea
    iTilt       = (iRatio / 2.4) ^ (-0.32 + 0.95 * (iEffBright - 0.5))

    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iEnergyNorm * iTilt
    iPhase[iMode] = frac(iMode * 0.483 + 0.19)
  od

  iBodyTrim = 0.34
  aBody = DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPhase) * iBodyTrim
  xout(aBody + aSlap)
endop

; Fragment ratios are independent of the intact body tuning.
opcode LeatherShardRatios():i[]
  iR[] fillarray 1, 1.80, 2.70, 3.60, 4.60, 5.60, 6.70, 7.80
  xout(iR)
endop

; Leather: warm slap + sparse accelerating fibrous rip
opcode LeatherFractureProfile():FractureMaterial
  iP:FractureMaterial init 603.0,  6.0e-7, 70.0, 1.70, 0.50, 0.12, \
                           50000.0, 1.50, 0.10, 0.10, 2, 7.5, \
                           0.15, 1.00, 0.45, 1.00, 1.00
  xout(iP)
endop

#endif
