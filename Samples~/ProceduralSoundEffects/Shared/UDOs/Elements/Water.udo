; SPDX-License-Identifier: MIT
; Water (element 2). Also implements material 12 for Impacts and Fractures.
#ifndef CSU_ELEMENTS_WATER_UDO
#define CSU_ELEMENTS_WATER_UDO ##

#ifndef CSU_CORE_FRACTUREPROFILE_UDO
#include "../Core/FractureProfile.udo"
#endif

; =============================================================================
; WaterImpact — Four-Act Physical Water Splash, Cavity & Droplets (Csound 7)
; =============================================================================
; The splash has four overlapping layers. The surface slap starts on contact.
; A delayed bubble marks the collapse of the air cavity. The wash fades under
; the falling droplets. Each wash band has its own noise source and a fixed
; filter so the spectrum can change without sweeping a resonant peak.
;
; For follow2, the release time is the time to decay by 60 dB.
;
; Exports:
;   - WaterDroplet : Discrete falling droplet (2 ms micro-strike + sample-smooth
;                    fast upward-chirping bubble, hard-gated against stray tones).
;   - PinchBubble  : Resonant air-cavity pinch-off voice (static cavity + core).
;   - WaterImpact  : 7-argument ImpactBody OpcodeDef conforming to ImpactPair.
; =============================================================================

; -----------------------------------------------------------------------------
; WaterDroplet
; Synthesizes one stochastic stream of discrete, crystal-clear falling water
; droplets. Each droplet fires only when `kAge > kRefract` (prevents blurry
; self-overlap) and produces:
;   1. A crisp 2 ms broadband surface strike ("tik", 1.5..7 kHz) at `kAge = 0`.
;   2. 2 ms later, a fast, liquid-smooth (`aInstF interp`) upward-chirping
;      Minnaert bubble (`+65%..+115%` pitch rise over `tau ~ 3..9 ms`, hard-
;      gated at `6.5*tau`) — the defining acoustic signature of falling drops.
; -----------------------------------------------------------------------------
opcode WaterDroplet(kEnv:k, kRate:k, iFMin:i, iFMax:i, iChirpLo:i, iChirpHi:i, iRefract:i):a
  kAge   init 10
  kTrig  dust 1, limit(kRate, 0, 45)
  ; Refractory guard ensures each droplet finishes cleanly instead of blurring.
  kFire  = (kTrig > 0 && kEnv > 0.000025 && kAge > iRefract ? 1 : 0)

  ; Draw droplet pitch, steepness of upward chirp, and dynamic contrast.
  kU     trandom kFire, 0, 1
  kFreq0 = limit(iFMin * ((iFMax / max(120, iFMin)) ^ (kU ^ 0.80)), 260, min(2800, sr * 0.32))
  kChirp trandom kFire, iChirpLo, iChirpHi
  ; [Design] Shorter high drops keep the spray clear. Bound the time constant to 2.4–8.8 ms.
  kTau   = limit(4.6 / max(260, kFreq0), 0.0024, 0.0088)
  ; Soft-compressed envelope draw prevents wild -5 dB late spikes while keeping
  ; crisp dynamic contrast between prominent hero drops and delicate small drops.
  kAmpU  trandom kFire, 0, 1
  kAmp0  = 0.34 + 0.66 * (kAmpU * kAmpU)
  kSoftE = tanh(kEnv * 75) / 75
  kGain  samphold kSoftE * kAmp0, kFire

  if kFire > 0 then
    kAge = 0
  else
    kAge += ksmps / sr
  endif

  ; --- Part A: 2 ms wet surface-strike micro-tik at droplet impact (t = 0) ---
  kSlapE = kGain * exp(-kAge / 0.0012) * (kAge < 0.006 ? 1 : 0)
  aN     rand 1, random:i(0.001, 0.999)
  ; Fixed splash band under the pitched droplet.
  aSlap1 butterhp aN, 1600
  aSlap  butterlp aSlap1, min(sr * 0.41, 6800)
  aSlap  = aSlap * interp(kSlapE) * 0.42

  ; --- Part B: Sample-smooth upward-chirping bubble (starts ~1.8 ms after tik) ---
  kBAge  = kAge - 0.0018
  kAlive = (kBAge >= 0 && kBAge < kTau * 6.5 ? 1 : 0)
  kAtt   = limit(kBAge / 0.0007, 0, 1)
  kDec   = (kAlive > 0 ? exp(-kBAge / kTau) : 0)
  kBEnv  = kGain * kAtt * kDec

  ; The short upward pitch sweep follows the initial tap.
  ; Interpolating frequency to a-rate eliminates zipper steps on fast chirps.
  kFNow  = limit(kFreq0 * (1 + kChirp * (1 - kDec)), 180, sr * 0.38)
  aFNow  interp kFNow
  aBEnv  interp kBEnv
  aBub   poscil aBEnv, aFNow
  ; Subtle Rayleigh-Plesset warmth (tiny 2nd harmonic from asymmetric radius).
  aBub   = aBub + 0.09 * aBub * aBub

  xout(aBub + aSlap)
endop

; -----------------------------------------------------------------------------
; PinchBubble
; The delayed impulse drives a fixed cavity resonance and a rising bubble tone.
; -----------------------------------------------------------------------------
opcode PinchBubble(aImp:a, iFreq:i, iChirp:i, iQ:i, iTauScale:i):a
  iF      = limit(iFreq, 110, min(1800, sr * 0.35))
  iTau    = limit((3.0 / iF) * iTauScale, 0.0045, 0.022)

  aEnvDet follow2 aImp, 0.0005, 0.015
  kDet    = downsamp(aEnvDet)
  kPrev   init 0
  kTrig   = (kDet > 0.00010 && kDet > kPrev * 1.35 ? 1 : 0)
  kPrev   = kDet

  kAge    init 10
  kPeak   init 0
  if kTrig > 0 then
    kAge  = 0
    kPeak = max(kPeak * 0.35, kDet)
  else
    kAge += ksmps / sr
    if kAge < 0.006 then
      kPeak = max(kPeak, kDet)
    endif
  endif

  kAlive  = (kAge < iTau * 7.0 ? 1 : 0)
  kAtt    = limit(kAge / 0.0022, 0, 1)
  kDec    = exp(-kAge / iTau) * kAlive
  kInstF  = limit(iF * (1 + iChirp * (1 - kDec)), 90, sr * 0.38)
  kCoreE  = kPeak * kAtt * kDec

  ; Sample-smooth Rayleigh-Plesset bubble core (warm fundamental + 2nd harmonic).
  aFNow   interp kInstF
  aCoreE  interp kCoreE
  aSin    poscil aCoreE, aFNow
  aWarm   = aSin + 0.16 * tanh(aSin * 3.0) * abs(aSin)

  ; The neck snap and cavity stay at fixed frequencies as the tone rises.
  kSnapE  = kPeak * exp(-kAge / 0.0048) * (kAge < 0.026 ? 1 : 0)
  aSnapN  rand 1, random:i(0.001, 0.999)
  aExcite = aSnapN * interp(kSnapE) * 0.85 + aImp * 0.35
  aCav    butterbp aExcite, iF, iF / max(2.5, iQ)
  aNeck   butterbp aSnapN * interp(kSnapE), limit(iF * 2.3, 450, min(3200, sr * 0.36)), limit(iF * 1.1, 220, 1800)

  xout(aWarm * 1.05 + aCav * 2.20 + aNeck * 0.85)
endop

; -----------------------------------------------------------------------------
; WaterImpact (conforms to the 7-argument ImpactBody OpcodeDef contract)
; Driven strictly by the shared contact waveform `aDrive`:
;   - `iPitch`   : Cavity pinch-off scale (lower ~180-240 Hz = heavy rock in
;                  tank with slower pinch-off; higher ~350-550 Hz = small stone
;                  in pond / brisk water-shield splash).
;   - `iDecay60` : Controls crown collapse, Worthington plume fallback timing,
;                  and falling-droplet / foam tail duration (~0.25..1.2 s).
;   - `iBright`  : Balances warm mid-band splash vs crisp entry spray & fizz.
;   - `iPos`     : Submersion depth (0 = shallow skim, 1 = deep cavity pinch-off).
;   - `iArea`    : Contact footprint (broader area = heavier splash sheet).
;   - `iGrain`   : Turbulence, foam effervescence, and falling-droplet density.
; -----------------------------------------------------------------------------
opcode WaterImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  iPosC     = limit(iPos, 0, 1)
  iDur      = limit(iDecay60, 0.14, 1.8)
  iSrScale  = sr / 48000
  iSrRoot   = sqrt(iSrScale)
  aDriveAbs = abs(aDrive) * iSrScale

  ; --- Physical cavity & Worthington-jet fallback choreography ---
  iCavF     = limit(iPitch * random:i(0.92, 1.08), 140, 720)
  iPinchDel = limit(0.030 + 23.0 / iCavF, 0.052, 0.185) * random:i(0.90, 1.10)
  iPreDel   = iPinchDel * random:i(0.55, 0.67)
  iPostDel  = iPinchDel + random:i(0.025, 0.045)
  iMidDel   = limit(iPinchDel + iDur * 0.24 * random:i(0.86, 1.14), 0.16, 0.35)
  ; Primary & secondary Worthington-jet fallback blobs (~360-720 ms).
  iPlume1   = limit(iPinchDel + iDur * 0.56 * random:i(0.85, 1.15), 0.25, 0.58)
  iPlume2   = limit(iPlume1   + iDur * 0.28 * random:i(0.80, 1.20), 0.38, 0.86)

  aImpPre   delay aDriveAbs, iPreDel
  aImpPinch delay aDriveAbs, iPinchDel
  aImpPost  delay aDriveAbs, iPostDel
  aImpMid   delay aDriveAbs, iMidDel
  aImpPlum1 delay aDriveAbs, iPlume1
  aImpPlum2 delay aDriveAbs, iPlume2

  ; ===========================================================================
  ; ACT 1: Surface slap
  ; ===========================================================================
  ; The high band fades in 45 ms, the middle band in 65 to 160 ms. The slap darkens as it dies.
  aEntMidE  follow2 aDriveAbs, 0.0005, limit(iPinchDel * 1.15, 0.065, 0.16)
  aEntHiE   follow2 aDriveAbs, 0.0004, 0.045
  aEntN1    rand 1, random:i(0.001, 0.999)
  aEntN2    rand 1, random:i(0.001, 0.999)
  aEntImp   dust2 downsamp(aEntMidE), 1600

  aEntMid   butterbp (aEntN1 * aEntMidE * 0.90 + aEntImp * 0.85), limit(1500 + 700 * iBright, 1100, 2600), 1500
  aEntHi1   butterhp aEntN2 * aEntHiE, limit(2600 + 1400 * iBright, 2000, 4800)
  aEntHi    butterlp aEntHi1, min(sr * 0.42, 9500 + 3000 * iBright)
  iEntryTrim = 13.0
  iAreaBoost = 5.0
  aAct1     = (aEntMid * 1.35 + aEntHi * (0.55 + 0.45 * iBright)) * (iEntryTrim + iAreaBoost * iArea) * iSrRoot

  ; ===========================================================================
  ; ACT 2: Collapse of the air cavity
  ; ===========================================================================
  iDepthG   = 0.62 + 0.50 * iPosC
  aPreCav   PinchBubble aImpPre,   iCavF * random:i(1.90, 2.30), 0.42, 7.5, 0.76
  aMainCav  PinchBubble aImpPinch, iCavF,                        0.38, 8.5, 1.02
  aPostCav  PinchBubble aImpPost,  iCavF * random:i(1.38, 1.72), 0.40, 8.0, 0.80
  iPreWeight  = 0.34
  iPostWeight = 0.28
  iCavityTrim = 18.0
  aAct2     = (aPreCav * iPreWeight + aMainCav * 1.00 + aPostCav * iPostWeight) * iCavityTrim * iDepthG

  ; ===========================================================================
  ; ACT 3: Wash and foam
  ; ===========================================================================
  ; Independent noise and dust impulses keep the three bands from moving in unison.
  aCrownEnv follow2 aImpPinch, 0.006, limit(iDur * 0.78, 0.22, 0.75)
  aMidEnv   follow2 aImpMid,   0.010, limit(iDur * 0.88, 0.25, 0.85)
  aPlum1Env follow2 aImpPlum1, 0.012, limit(iDur * 1.15, 0.30, 1.15)
  aPlum2Env follow2 aImpPlum2, 0.016, limit(iDur * 1.10, 0.28, 1.10)

  ; Wash is strongest during crown splash (90-300 ms), then recedes smoothly to
  ; a light frothy bed while the falling droplets & plume blobs shine through.
  aWashRaw  = aEntMidE * 0.25 + aCrownEnv * 0.88 + aMidEnv * 0.60 + aPlum1Env * 0.55 + aPlum2Env * 0.35
  aWashEnv  tone aWashRaw, 22
  kWashEnv  = downsamp(aWashEnv)
  kWashAct  = tanh(kWashEnv * 220)

  ; Independent choppy liquid clump envelopes per band (uncorrelated water sheets).
  aClump1   = 0.25 + 0.75 * abs(randi:a(1, 9 + 5 * iGrain,    random:i(0.001, 0.999)))
  aClump2   = 0.22 + 0.78 * abs(randi:a(1, 24 + 16 * iGrain,  random:i(0.001, 0.999)))
  aClump3   = 0.20 + 0.80 * abs(randi:a(1, 42 + 24 * iBright, random:i(0.001, 0.999)))

  ; Each wash band combines continuous turbulence with separate grains.
  kDenLo    = 75  + (320 + 700 * iGrain)  * kWashAct
  kDenMid   = 110 + (500 + 1050 * iGrain) * kWashAct
  kDenHi    = 140 + (600 + 1250 * iGrain) * kWashAct

  aGLo      dust2 1, kDenLo
  aGMid     dust2 1, kDenMid
  aGHi      dust2 1, kDenHi
  aNLo      rand 1, random:i(0.001, 0.999)
  aNMid     rand 1, random:i(0.001, 0.999)
  aNHi      rand 1, random:i(0.001, 0.999)

  ; Static natural liquid bands (450-1050 Hz slosh, 1050-2700 Hz wet splash,
  ; 2800-8800 Hz foam and fizz).
  aBandLo   butterbp (aGLo  * 0.85 + aNLo  * 0.32) * aWashEnv * aClump1, 700,  600
  aBandMid  butterbp (aGMid * 0.95 + aNMid * 0.34) * aWashEnv * aClump2, 1680, 1480
  aBandHi1  butterhp (aGHi  * 1.00 + aNHi  * 0.22) * aWashEnv * aClump3, limit(2900 + 900 * iBright, 2400, 4400)
  aBandHi   butterlp aBandHi1, min(sr * 0.42, 8000 + 3000 * iBright)

  iSloshWeight  = 1.75
  iSplashWeight = 1.65
  iFoamBase     = 0.42
  iFoamBoost    = 0.38
  iWashTrim     = 18.0
  iGrainBoost   = 10.0
  aAct3     = (aBandLo * iSloshWeight + aBandMid * iSplashWeight + aBandHi * (iFoamBase + iFoamBoost * iBright)) \
              * (iWashTrim + iGrainBoost * iGrain) * iSrRoot

  ; ===========================================================================
  ; ACT 4 (160..1050 ms): Crisp, well-defined falling droplets & plume blobs
  ; ===========================================================================
  ; The first two splashes follow the returning plume. Five streams of smaller
  ; drops have separate pitch ranges and minimum intervals between events.
  aBlob1    PinchBubble aImpPlum1, limit(iCavF * random:i(1.45, 2.25), 320, 1050), 0.62, 7.2, 0.68
  aBlob2    PinchBubble aImpPlum2, limit(iCavF * random:i(1.85, 2.95), 420, 1350), 0.68, 7.0, 0.58
  iPlumeTrim = 12.5
  aBlobs    = (aBlob1 * 0.42 + aBlob2 * 0.30) * iPlumeTrim * (0.70 + 0.35 * iPosC)

  ; Discrete falling droplet streams (active reliably across 170..950 ms).
  kCrown    = downsamp(aCrownEnv)
  kMid      = downsamp(aMidEnv)
  kPlum1    = downsamp(aPlum1Env)
  kPlum2    = downsamp(aPlum2Env)
  kDropEnv  = kCrown * 0.65 + kMid * 1.00 + kPlum1 * 1.25 + kPlum2 * 1.05
  ; High-sensitivity gate keeps droplet firing active throughout the tail while
  ; still shutting off cleanly once the splash finishes.
  kDropAct  = tanh(kDropEnv * 1100)
  kDRate    = (3.8 + 8.5 * iGrain) * kDropAct

  iDropLo   = limit(iCavF * 1.50, 440, 860)
  iDropMid  = limit(iCavF * 3.00, 860, 1620)
  iDropHi   = limit(iCavF * 5.40 * (0.85 + 0.30 * iBright), 1550, 2650)

  ; Distinct pitch bands & refractory windows (45-85 ms) for crisp separation.
  aD1 WaterDroplet kDropEnv,                    kDRate * 0.85, iDropLo,      iDropMid,     0.75, 1.25, 0.072
  aD2 WaterDroplet kMid * 0.9 + kPlum1 * 1.25,  kDRate * 1.00, iDropLo*1.3,  iDropHi*0.85, 0.80, 1.30, 0.058
  aD3 WaterDroplet kDropEnv,                    kDRate * 1.15, iDropMid,     iDropHi,      0.75, 1.20, 0.045
  aD4 WaterDroplet kPlum1 * 1.1 + kPlum2 * 1.3, kDRate * 0.95, iDropMid*1.1, iDropHi,      0.82, 1.30, 0.052
  aD5 WaterDroplet kPlum2 * 1.35 + kMid * 0.65, kDRate * 0.85, iDropLo*1.1,  iDropMid*1.2, 0.78, 1.25, 0.080

  iDropletTrim = 19.5
  aDrops    = (aD1 * 1.05 + aD2 * 1.10 + aD3 * 0.95 + aD4 * 1.00 + aD5 * 0.95) * iDropletTrim
  aAct4     = aBlobs + aDrops

  ; Trim the combined splash and roll off energy below 65 Hz.
  iSplashTrim = 1.55
  iLowCutHz   = 65
  aOut butterhp (aAct1 + aAct2 + aAct3 + aAct4) * iSplashTrim, iLowCutHz
  xout(aOut)
endop

; Water: fluid splash rupture burst
opcode WaterFractureProfile():FractureMaterial
  iP:FractureMaterial init 320.0,  4.0e-7, 40.0, 1.60, 0.60, 0.18, \
                           1800.0,  8.00, 0.18, 0.15, 4, 2.0, \
                           1.00, 1.00, 0.00, 1.00, 0.90
  xout(iP)
endop

; -----------------------------------------------------------------------------
; ElemWaterBed (Element 2)
; Rolling wave/eddy swells + dynamic liquid body bands + crisp crest foam sheen
; + deep ocean/undertow sub-swell (`kSubW`).
; Returns `(aL, aR, kEddyL)` to drive organic Minnaert bubble clusters.
; -----------------------------------------------------------------------------
opcode ElemWaterBed(kAmp:k, kTurb:k, kPit:k, kBrt:k, kSubW:k):(a, a, k)
  aN1 noise 1, 0
  aN2 noise 1, 0

  kWavePh  phasor 0.14 + 0.22 * kTurb
  kSurfLFO = 0.14 + 0.86 * (limit(0.5 + 0.5 * sin(6.2831853 * kWavePh), 0.0, 1.0) ^ 1.8)
  kEddyL   rspline 0.15, 1.0, 0.40 + 0.70 * kTurb, 1.3 + 2.2 * kTurb
  kEddyR   rspline 0.15, 1.0, 0.44 + 0.70 * kTurb, 1.4 + 2.2 * kTurb
  kEddyL   = limit(kEddyL, 0.0, 1.0)
  kEddyR   = limit(kEddyR, 0.0, 1.0)

  ; Sweeping liquid resonant bands
  kFlowAmt = 0.08 + 0.72 * (kTurb ^ 1.25)
  kFW1     = limit((240 + 580 * kEddyL + 380 * kBrt) * kPit, 120, 3000)
  kFW2     = limit((290 + 600 * kEddyR + 380 * kBrt) * kPit, 120, 3200)
  aFlL     butterbp aN1 * kSurfLFO * kEddyL, kFW1, kFW1 * 0.55
  aFlR     butterbp aN2 * kSurfLFO * kEddyR, kFW2, kFW2 * 0.55

  ; Bubbly white-water foam crest (only blooms at the top of each wave/eddy)
  kFoamG   = kSurfLFO * (kEddyR ^ 2.2)
  kFSpr    = limit((2800 + 3400 * kBrt) * kPit, 1100, sr * 0.38)
  aSpL     butterbp aN1 * kFoamG, kFSpr, kFSpr * 0.72
  aSpR     butterbp aN2 * (kSurfLFO * (kEddyL ^ 2.2)), kFSpr * 1.11, kFSpr * 0.72

  ; Deep liquid undertow swell
  aLiqL    butterhp butterlp(aN1 * (0.25 + 0.75 * kEddyL) * kSurfLFO, limit(185 * kPit, 75, 400)), 30
  aLiqR    butterhp butterlp(aN2 * (0.25 + 0.75 * kEddyR) * kSurfLFO, limit(200 * kPit, 75, 400)), 30
  kSubMul  = 1.25 + 1.35 * limit(kSubW, 0, 1)

  iFlowWeight = 0.92
  iSprayBase  = 0.16
  iSprayBoost = 0.58
  iDrive      = 1.06
  iOutputTrim = 0.42
  aOutL = tanh((aFlL * iFlowWeight * kFlowAmt + aSpL * (iSprayBase + iSprayBoost * kTurb * kBrt) \
            + aLiqL * kSubMul) * iDrive) * iOutputTrim * kAmp
  aOutR = tanh((aFlR * iFlowWeight * kFlowAmt + aSpR * (iSprayBase + iSprayBoost * kTurb * kBrt) \
            + aLiqR * kSubMul) * iDrive) * iOutputTrim * kAmp
  xout(aOutL, aOutR, kEddyL)
endop

; [Design] Rising bubble chirp inspired by Farnell, Practical 12. Pitch is set by ear.
opcode ElemWaterBubbleVoice(iAmpIn:i, iPit:i, iBrt:i, iWh:i, iDet:i):(a, a, i)
  iAmp  = iAmpIn * random:i(0.32, 1.0)
  iPan  random 0.08, 0.92
  iU    random 0, 1
  iExp  = 1.95 - 0.45 * iDet
  iF0   = limit((140 + 2250 * (iU ^ iExp)) * (0.62 + 0.80 * iBrt) * iPit, 95, sr * 0.36)
  iDur  = limit(0.012 + 0.072 * ((1 - iU) ^ 1.3), 0.011, 0.092)
  iRise = 1.20 + 0.62 * iWh + random:i(0.0, 0.22)
  kFreq expseg iF0, iDur, min(iF0 * iRise, sr * 0.40)
  aEnv  expseg 0.01, 0.0015, 1.0, max(0.005, iDur - 0.0015), 0.002
  iSize = 0.24 + 0.22 * (1 - iU)
  aBub  poscil aEnv * iAmp * iSize, kFreq
  aL, aR pan2 aBub, iPan
  xout(aL, aR, iDur)
endop

opcode ElemWaterSurge(aN1:a, aN2:a, iStr:i, iPit:i):(a, a, i)
  ; Water Splash Surge: cavity plunge + bubbly foam spray crest
  iDur = 0.68
  kEnv expseg 0.01, 0.022, 1.0, 0.658, 0.002
  kFc  expseg limit(360 * iPit, 180, 1200), 0.055, limit(3200 * iPit, 1000, 6800), 0.625, limit(520 * iPit, 220, 1800)
  aPl  butterbp aN1 * expseg(1, 0.03, 0.5, 0.22, 0.002), limit(420 * iPit, 200, 1100), 340
  aFmL butterbp aN1 * expseg(0.01, 0.030, 1.0, 0.45, 0.002), limit(4600 * iPit, 2200, sr * 0.39), 2600
  aFmR butterbp aN2 * expseg(0.01, 0.035, 1.0, 0.45, 0.002), limit(5100 * iPit, 2400, sr * 0.40), 2600
  iSplashWeight = 1.75
  iPlumeWeight  = 1.85
  iFoamWeight   = 0.62
  iOutputTrim   = 0.70
  aL   = tanh((butterbp(aN1 * kEnv, kFc, kFc * 0.85) * iSplashWeight + aPl * iPlumeWeight \
            + aFmL * iFoamWeight) * iStr) * iOutputTrim
  aR   = tanh((butterbp(aN2 * kEnv, kFc * 1.09, kFc * 0.85) * iSplashWeight + aPl * iPlumeWeight \
            + aFmR * iFoamWeight) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemWaterBurst(aN1:a, aN2:a, iStr:i, iPit:i):(a, a, i)
  ; Wave Crash: massive tidal cavity slam + cascading bubbly white-water foam crest
  iDur  = 1.45
  kEnv  expseg 0.01, 0.035, 1.0, 0.32, 0.58, 1.095, 0.001
  kFc   expseg limit(3600 * iPit, 1300, 7400), 0.20, limit(920 * iPit, 380, 2500), 1.25, limit(320 * iPit, 150, 980)
  aSubL butterhp butterlp(aN1 * expseg(1, 0.08, 0.6, 0.65, 0.002), limit(240 * iPit, 110, 520)), 28
  aSubR butterhp butterlp(aN2 * expseg(1, 0.08, 0.6, 0.65, 0.002), limit(260 * iPit, 110, 520)), 28
  aFmE  expseg 0.005, 0.065, 1.0, 0.42, 0.48, 0.96, 0.001
  aFmL  butterbp aN1 * aFmE, limit(4800 * iPit, 2000, sr * 0.39), 3000
  aFmR  butterbp aN2 * aFmE, limit(5300 * iPit, 2200, sr * 0.40), 3000
  iSplashWeight = 2.1
  iBassWeight   = 3.0
  iFoamWeight   = 0.78
  iOutputTrim   = 0.84
  aL    = tanh((butterbp(aN1 * kEnv, kFc, kFc * 0.95) * iSplashWeight + aSubL * iBassWeight \
            + aFmL * iFoamWeight) * iStr) * iOutputTrim
  aR    = tanh((butterbp(aN2 * kEnv, kFc * 1.08, kFc * 0.95) * iSplashWeight + aSubR * iBassWeight \
            + aFmR * iFoamWeight) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemWaterFlight(aAir:a, iPit:i, iOpen:i, iTurb:i, iDet:i, iWh:i, kGust:k):a
  ; Water: shifting liquid bands, foam and a resonant stream of bubbles.
  kFlow = (240 + 580 * kGust + 380 * iOpen) * iPit
  aFlow butterbp aAir, kFlow, 0.55 * kFlow
  aFoam butterbp aAir, min(sr * 0.38, (2800 + 3400 * iOpen) * iPit), 1600
  kBubble rspline 0.65, 1.8, 9, 26
  aDrops dust2 1, 25 + 115 * iDet
  aRipple mode aDrops, limit((620 + 540 * iOpen) * iPit * kBubble, 180, sr * 0.28), 32 + 28 * iWh
  aBody = aFlow * (0.40 + 0.60 * iTurb) + aFoam * kGust * iOpen * 0.40 + aRipple * (0.20 + 0.22 * iDet) * sqrt(iPit)
  xout(aBody)
endop

#endif
