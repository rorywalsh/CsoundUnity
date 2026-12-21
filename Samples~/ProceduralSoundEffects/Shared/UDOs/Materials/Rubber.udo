; SPDX-License-Identifier: MIT
; Rubber (material 7). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_RUBBER_UDO
#define CSU_MATERIALS_RUBBER_UDO ##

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
; RUBBER / ELASTIC BALL (Basketball / soccer ball / bouncy rubber ball)
; =============================================================================
; Algorithmic choices (inspired by Andy Farnell's bouncing ball synthesis,
; generalized to react directly to the shared two-body contact signal `aDrive`):
;   - Layer 1: Pressurized air-cavity elastic pitch-drop:
;     When an inflated/elastic ball compresses on impact, internal pressure and
;     wall tension spike momentarily, pushing the fundamental upward before it
;     relaxes back to `iPitch`. Tracking `abs(aDrive)` via `follow2` makes the
;     pitch-drop depth and brief FM wall wobble scale naturally with real impact
;     velocity, mass and partner hardness (harder hit -> stronger chirp).
;   - Layer 2: Spherical rubber shell modal bank (8 modes, 1.00..6.40x):
;     Hollow rubber balls (basketball, dodgeball, tennis ball) exhibit a clear
;     hollow "ping" cluster in 2x..3.6x that decays cleanly while viscoelastic
;     rubber damping (`iRatio^0.72`) rolls off harsh high frequencies.
;   - Layer 3: Tactile rubber skin slap (`ContactRoughness`, 450..4200 Hz)
;     enters the modal drive so the rubber surface stays cohesive with the shell.
; =============================================================================
opcode RubberImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  ; Spherical pressurized air-cavity + rubber wall ratios (basketball / hollow
  ; sports ball). On a real inflated basketball (~108 Hz fundamental), the
  ; pressurized internal air cavity produces a warm ~108 Hz thump and a hallmark
  ; hollow "ping" cluster around 2.6x..3.7x (~285..400 Hz) while higher rubber
  ; shell modes damp rapidly via viscoelastic hysteresis.
  iRatios[]  fillarray 1.00, 1.84, 2.68, 3.02, 3.58, 4.35, 5.28, 6.40
  iWeights[] fillarray 0.78, 0.52, 1.18, 0.86, 0.72, 0.42, 0.26, 0.16
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.80 + 0.20 * iPosC
  iEffBright = limit(iBright + 0.08 * (1 - iPosC), 0, 1)

  ; Tactile rubber skin slap (450..3200 Hz, ~5-9 ms) injected into the modal drive
  ; plus a small direct slap component so the ball's rubber skin feels crisp on stone.
  aSkin ContactRoughness aDrive, iGrain, 0.0004, 0.0045 + 0.005 * iGrain, \
                         450, limit(1600 + 2400 * iEffBright, 1100, 4200), 1.35
  aExcite = aDrive + aSkin

  ; --- Layer 1: Drive-reactive pressurized air-cavity pitch relaxation ---
  ; Note: `follow2` release is a 60 dB decay time (T60), so `iCavT60` must be
  ; ~1.4x `iDecay60` for the fundamental elastic thump to ring naturally.
  iBendT60  = limit(iDecay60 * 0.72, 0.045, 0.240)
  iCavT60   = limit(iDecay60 * 1.45, 0.090, 0.580)
  aDriveAbs = abs(aDrive) * (sr / 48000)
  aBendEnv  follow2 aDriveAbs, 0.0005, iBendT60
  aCavEnv   follow2 aDriveAbs, 0.0010, iCavT60

  ; Smooth compression pitch-drop: internal pressure spikes on impact (+28..62%),
  ; then relaxes smoothly back down to `iPitch` as the ball rebounds.
  aBend     = tanh(aBendEnv * 85)
  iChirp    = 0.28 + 0.42 * iEffBright
  aInstFreq = limit(iPitch * (1 + iChirp * (aBend ^ 1.15)), 30, sr * 0.35)
  ; Gentle elastic membrane modulation (clean, warm Farnell wobble without harsh buzz).
  aMod      poscil aInstFreq * (0.06 + 0.08 * iEffBright) * aBend, min(sr * 0.35, iPitch * 1.92)
  aCavOsc   poscil 1, limit(aInstFreq + aMod, 25, sr * 0.40)
  ; Second air-cavity resonance (~2.68x) tracks a subtle fraction of the pressure chirp
  ; to give the unmistakable hollow basketball "boing-ping" bounce character.
  aPingFreq = limit(iPitch * 2.68 * (1 + iChirp * 0.38 * aBend), 60, sr * 0.38)
  aPingEnv  follow2 aDriveAbs, 0.0008, limit(iDecay60 * 1.15, 0.070, 0.420)
  aPingOsc  poscil 1, aPingFreq
  ; [Design] Balance the hollow cavity against the higher ping of the shell.
  iCavityWeight = 11.5
  iPingBase     = 4.2
  iPingBoost    = 3.8
  aCavity   butterhp (aCavOsc * aCavEnv * iCavityWeight + aPingOsc * aPingEnv * (iPingBase + iPingBoost * iEffBright)), 42

  ; --- Layer 2: Spherical rubber shell modal bank ---
  for iRatio, iMode in iRatios do
    iF = iPitch * iRatio
    iFreq[iMode] = iF
    ; Viscoelastic rubber damping keeps 1x..3.6x resonant while rolling off highs smoothly.
    iD = max(0.010, iDecay60 * iPosDamp / (iRatio ^ 0.72))
    iDecay[iMode] = iD

    iEnergyNorm = (iDecay60 * iPosDamp / iD) ^ 0.40
    iShape      ClampedPosWeight iRatio, iPosC, 0.58, 0.88, 0.18
    iCoverage   ContactAreaWeight iRatio, iArea
    iTilt       = (iRatio / 2.4) ^ (-0.20 + 0.95 * (iEffBright - 0.5))

    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iEnergyNorm * iTilt
    iPhase[iMode] = frac(iMode * 0.382 + 0.14)
  od

  iShellTrim = 0.28
  iSkinTrim  = 0.45
  aShell = DriveModalBank(aExcite, iFreq, iDecay, iLevel, iPhase) * iShellTrim
  xout(aCavity + aShell + aSkin * iSkinTrim)
endop

; Ratios for the four-mode shard bank.
opcode RubberShardRatios():i[]
  iR[] fillarray 1, 1.64, 2.38, 3.15, 4.02, 4.95, 5.90, 6.95
  xout(iR)
endop

; Rubber: elastic pressurized pop / snap-back
opcode RubberFractureProfile():FractureMaterial
  iP:FractureMaterial init 280.0,  5.5e-7, 45.0, 1.45, 0.58, 0.22, \
                           2500.0,  1.00, 0.12, 0.58, 4, 4.0, \
                           1.00, 1.00, 0.00, 1.00, 1.00
  xout(iP)
endop

#endif
