; SPDX-License-Identifier: MIT
; Glass (material 2). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_GLASS_UDO
#define CSU_MATERIALS_GLASS_UDO ##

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
; GLASS (Bottle / tumbler / pane)
; =============================================================================
; Algorithmic choices:
;   - [Design] Close modes (6.12/6.24/6.48 and 9.74/9.87) beat against each
;     other to give a bottle tap its shimmer.
;   - Slow high-frequency damping slope (`iRatio^0.34`) sustains clear upper
;     partials (1.5-10 kHz) with minimal low-end weight and zero external noise.
; =============================================================================
opcode GlassImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[]  fillarray 1.00, 2.26, 3.27, 4.12, 4.78, 5.35, 6.12, 6.24, \
                       6.48, 7.30, 8.53, 9.74, 9.87, 12.35, 15.10, 18.40
  iWeights[] fillarray 0.18, 0.16, 0.24, 0.26, 0.34, 0.42, 0.92, 1.18, \
                       1.10, 0.28, 0.34, 0.72, 0.80, 0.36, 0.28, 0.20
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  ; Ultra-brief vitreous contact tick (>3.2 kHz, <3.5 ms) into the modal bank.
  aTick ContactRoughness aDrive, iGrain, 0.00012, 0.0018 + 0.0020 * iGrain, \
                         3200, min(sr * 0.43, 9500 + 6000 * iBright), 1.4
  aExcite = aDrive + aTick

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.62 + 0.38 * (iPosC ^ 0.7)
  iEffBright = limit(iBright + 0.10 * (1 - iPosC), 0, 1)

  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    iD = max(0.012, iDecay60 * iPosDamp / (iRatio ^ 0.34))
    iDecay[iMode] = iD

    iEnergyNorm = (iDecay60 * iPosDamp / iD) ^ 0.35
    iShape      ClampedPosWeight iRatio, iPosC, 0.38, 0.82, 0.20
    iCoverage   ContactAreaWeight iRatio, iArea
    ; Pivot spectral tilt around the dominant 6x beating cluster.
    iTilt       = (iRatio / 6.0) ^ (-0.15 + 1.05 * (iEffBright - 0.5))

    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iEnergyNorm * iTilt
    iPhase[iMode] = frac(iMode * 0.417 + 0.09)
  od

  iBankTrim = 0.145
  xout(DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPhase) * iBankTrim)
endop

; Fragment ratios are independent of the intact body tuning.
opcode GlassShardRatios():i[]
  iR[] fillarray 1, 1.52, 4.24, 6.41, 10.85, 16.30, 21.93, 32.9
  xout(iR)
endop

; Glass: low Rayleigh damping, explosive 4-gen shatter + rich glass dust
opcode GlassFractureProfile():FractureMaterial
  iP:FractureMaterial init 6.02,   3.1e-8,  8.0, 2.10, 0.85, 1.30, \
                           80.0,   20.00, 1.00, 0.65, 0, 0.0, \
                           1.00, 1.00, 0.00, 1.00, 1.00
  xout(iP)
endop

#endif
