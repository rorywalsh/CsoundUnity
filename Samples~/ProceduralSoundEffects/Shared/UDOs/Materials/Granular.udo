; SPDX-License-Identifier: MIT
; Granular (material 8). The impact takes contact pressure, Hz, T60, brightness, position, area and grain.
#ifndef CSU_MATERIALS_GRANULAR_UDO
#define CSU_MATERIALS_GRANULAR_UDO ##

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
; GRANULAR (Dirt / Gravel / Sand / Packed Snow)
; =============================================================================
; Algorithmic choices (PhISM-inspired granular collision physics):
;   - Loose granular terrain combines two physically distinct components:
;     1. A heavily damped low ground thud (6 short modes, 1x..3.95x) representing
;        the packed soil/bed beneath the loose grains.
;     2. A stochastic micro-collision grain swarm driven by the decaying impact
;        envelope (`aSwarmEnv` over `iDecay60`). Discrete random spikes whose
;        density scales with `iGrain` excite 4 high-frequency pebble/sand
;        bandpass formants (`4.5x..21x`), creating distinct crunching particles
;        rather than continuous hiss.
;   - Lower `iPitch`/`iBright` -> heavy dirt/earth; higher -> gravel/sand/snow.
; =============================================================================
opcode GranularImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iRatios[]  fillarray 1.00, 1.38, 1.85, 2.42, 3.12, 3.95
  iWeights[] fillarray 0.72, 1.00, 0.85, 0.64, 0.45, 0.30
  iCount = lenarray(iRatios)
  iFreq[]  init iCount
  iDecay[] init iCount
  iLevel[] init iCount
  iPhase[] init iCount

  iPosC      = limit(iPos, 0, 1)
  iPosDamp   = 0.78 + 0.22 * iPosC
  iEffBright = limit(iBright + 0.10 * (1 - iPosC), 0, 1)
  ; --- Layer 1: Damped soil/ground base thud ---
  ; Center hits (iPos -> 1) excite fuller low ground thud and deeper loose bed;
  ; edge/packed border hits (iPos -> 0) stay tighter and slightly brighter.
  iThudDec = min(0.068, max(0.018, iDecay60 * 0.45 * iPosDamp))
  for iRatio, iMode in iRatios do
    iFreq[iMode]  = iPitch * iRatio
    iDecay[iMode] = max(0.005, iThudDec / (iRatio ^ 0.90))
    iShape        ClampedPosWeight iRatio, iPosC, 0.45, 0.82, 0.20
    iCoverage     ContactAreaWeight iRatio, iArea
    iTilt         = (iRatio / 1.8) ^ (-0.40 + 0.85 * (iEffBright - 0.5))
    iLevel[iMode] = iWeights[iMode] * iShape * iCoverage * iTilt
    iPhase[iMode] = frac(iMode * 0.517 + 0.12)
  od
  iThudTrim = 0.16
  aThud = DriveModalBank(aDrive, iFreq, iDecay, iLevel, iPhase) * iThudTrim

  ; --- Layer 2: Stochastic gravel/sand/dirt micro-collision swarm ---
  ; Uses Csound's native bipolar Poisson impulse generator `dust2` with k-rate
  ; density modulation so particle collision rate decays naturally as grains settle,
  ; plus native 1/f `pinker` noise for a warmer earthy dust bed than white noise.
  aSwarm init 0
  if iGrain > 0 then
    aDriveAbs  = abs(aDrive) * (sr / 48000)
    aSwarmEnv  follow2 aDriveAbs, 0.0012, limit(iDecay60 * (0.48 + 0.25 * iGrain) * iPosDamp, 0.020, 0.35)
    kEnv       = downsamp(aSwarmEnv)
    kNorm      = tanh(kEnv * 45)
    ; Higher iGrain -> denser fine grains (sand/snow); loose center scatters slightly more grains.
    iPeakDens  = (220 + 1900 * (iGrain ^ 1.8)) * (0.86 + 0.28 * iPosC)
    kDensity   = 35 + iPeakDens * kNorm
    aImpulses  dust2 kEnv * sqrt(450 / iPeakDens), kDensity
    ; 4 resonant grain formants (`mode`) give stony/earthy particle colour.
    iF1 = limit(iPitch * 4.6,  550, sr * 0.34)
    iF2 = limit(iPitch * 8.4,  950, sr * 0.36)
    iF3 = limit(iPitch * 14.2, 1600, sr * 0.38)
    iF4 = limit(iPitch * 22.5, 2600, sr * 0.40)
    aG1 mode aImpulses, iF1, 9
    aG2 mode aImpulses, iF2, 12
    aG3 mode aImpulses, iF3, 14
    aG4 mode aImpulses, iF4, 16
    aParticles = (aG1 * (1.15 - 0.4 * iEffBright) + aG2 * 0.95 + aG3 * (0.55 + 0.7 * iEffBright) + aG4 * (0.25 + 0.9 * iEffBright))
    ; Subtle 1/f pink dust bed underneath discrete particle clinks.
    aPink   pinker
    aDustHp butterhp aPink, 750
    aDust   butterlp aDustHp, min(sr * 0.40, 2600 + 6200 * iEffBright)
    ; [Design] Balance individual grain impacts against the continuous dust layer.
    iParticleWeight = 3.4
    iDustWeight     = 11.0
    aSwarm  = (aParticles * iParticleWeight + aDust * aSwarmEnv * iDustWeight) * ((0.8 + 2.6 * iGrain) * sqrt(sr / 48000))
  endif

  xout(aThud + aSwarm)
endop

; Granular: collapsing dirt/gravel crumble + heavy dust cloud
opcode GranularFractureProfile():FractureMaterial
  iP:FractureMaterial init 240.0,  3.2e-7, 24.0, 1.50, 0.65, 0.36, \
                           90.0,   26.00, 0.72, 0.24, 0, 0.0, \
                           1.00, 1.00, 0.00, 1.00, 0.90
  xout(iP)
endop

#endif
