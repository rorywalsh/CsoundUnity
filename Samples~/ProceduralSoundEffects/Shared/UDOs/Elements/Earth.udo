; SPDX-License-Identifier: MIT
; Earth (element 4). For solid stone and loose ground see Materials/Stone.udo and Materials/Granular.udo.
#ifndef CSU_ELEMENTS_EARTH_UDO
#define CSU_ELEMENTS_EARTH_UDO ##

#ifndef CSU_CORE_EXCITER_UDO
#include "../Core/Exciter.udo"
#endif

; -----------------------------------------------------------------------------
; ElemEarthBed (Element 4)
; Low pulses, short stick-slip cracks and a sustained drone.
; Returns `(aL, aR, kQEnvL)` to drive tumbling rock/gravel cascades.
; -----------------------------------------------------------------------------
opcode ElemEarthBed(kAmp:k, kTurb:k, kPit:k, kBrt:k, kWh:k, kSubW:k):(a, a, k)
  aN1 noise 1, 0
  aN2 noise 1, 0

  kQuakeL rspline 0.0, 1.0, 0.16 + 0.42 * kTurb, 0.52 + 1.45 * kTurb
  kQuakeR rspline 0.0, 1.0, 0.18 + 0.42 * kTurb, 0.56 + 1.45 * kTurb
  kQuakeL = limit(kQuakeL, 0.0, 1.0)
  kQuakeR = limit(kQuakeR, 0.0, 1.0)
  kQEnvL  = 0.08 + 1.15 * (kQuakeL ^ 2.4)
  kQEnvR  = 0.08 + 1.15 * (kQuakeR ^ 2.4)

  kFSub   = limit((58 + 24 * kQuakeL) * kPit, 28, 155)
  aSubL   butterhp butterlp(aN1 * kQEnvL, kFSub), 19
  aSubR   butterhp butterlp(aN2 * kQEnvR, kFSub * 1.06), 19

  ; Stick-slip basalt stress fractures surging with tectonic shifts
  aSlipL  dust 1, (4 + 46 * kTurb) * (0.25 + 1.25 * kQEnvL)
  aSlipR  dust 1, (5 + 50 * kTurb) * (0.25 + 1.25 * kQEnvR)
  kFBasL  = limit((70 + 72 * kBrt) * kPit * (0.82 + 0.36 * kQuakeL), 36, 280)
  kFBasR  = limit((76 + 74 * kBrt) * kPit * (0.82 + 0.36 * kQuakeR), 38, 300)
  aBasL   mode aSlipL * 2.0, kFBasL, 4.2
  aBasR   mode aSlipR * 2.0, kFBasR, 4.2
  aBasL   += mode(aSlipL * 1.1, kFBasL * 1.63, 4.8)
  aBasR   += mode(aSlipR * 1.1, kFBasR * 1.58, 4.8)

  ; Subterranean lithic harmonic drone
  kFSt    = limit(40 * kPit, 25, 115)
  aSt1    poscil 0.32 * kWh * (0.20 + 0.90 * kQEnvL), kFSt
  aSt2    poscil 0.18 * kWh * (0.20 + 0.90 * kQEnvR), kFSt * 1.498
  kSubMul = 10.5 + 5.0 * limit(kSubW, 0, 1)

  ; [Design] Set the rocky texture relative to the low rumble before saturation.
  iRockWeight = 1.05
  iDrive      = 1.25
  iOutputTrim = 0.76
  aOutL   = tanh((aSubL * kSubMul + aBasL * iRockWeight + aSt1 + aSt2 * 0.7) * iDrive) * iOutputTrim * kAmp
  aOutR   = tanh((aSubR * kSubMul + aBasR * iRockWeight + aSt1 * 0.85 + aSt2) * iDrive) * iOutputTrim * kAmp
  xout(aOutL, aOutR, kQEnvL)
endop

; Earth boulder thump, stone clack & dry gravel grain
opcode ElemEarthGritVoice(iAmpIn:i, iPit:i, iBrt:i, iDet:i):(a, a, i)
  iAmp  = iAmpIn * random:i(0.38, 1.0)
  iPan  random 0.12, 0.88
  iRoll random 0, 1
  aOut  = 0
  iDur  = 0.03

  if iRoll < 0.28 * (1.2 - 0.6 * iBrt) then
    iDur random 0.032, 0.075
    aEx  mpulse iAmp * 1.4, 0
    aN   noise 1, 0
    aEnv expseg 1, 0.003, 0.40, max(0.012, iDur - 0.003), 0.001
    iFc  = limit(random:i(110, 380) * iPit, 65, 900)
    aOut = tanh((mode(aEx, iFc, 3.2) * 1.1 + butterlp(aN * aEnv, iFc * 1.4) * iAmp * 1.6) * 1.4) * 0.56
  else
    iDur random 0.009, 0.030
    aImp, aBip BipImpulse 2.2, 0.00022, 0.82
    aN   noise 1, 0
    aEnv expseg 1, 0.0009, 0.28, max(0.005, iDur - 0.0009), 0.001
    iFc  = limit(random:i(550, 3800) * (0.60 + 0.80 * iBrt) * iPit, 280, sr * 0.38)
    aCl  = mode(aBip * iAmp, iFc, random:i(3.0, 5.5)) * 0.70
    aGr  butterbp aN * aEnv * 0.90, iFc * 1.12, iFc * 0.78
    aOut = tanh((aCl + aGr * iAmp * 1.25) * 1.35) * 0.46
  endif

  aL, aR pan2 aOut, iPan
  xout(aL, aR, iDur)
endop

opcode ElemEarthSurge(aN1:a, aN2:a, iStr:i, iPit:i):(a, a, i)
  ; Earth Seismic Stomp: heavy fault thud + sub shockwave
  iDur  = 0.68
  kEnv  expseg 1, 0.04, 0.75, 0.64, 0.002
  aSubL butterhp butterlp(aN1 * kEnv, limit(110 * iPit, 50, 240)), 20
  aSubR butterhp butterlp(aN2 * kEnv, limit(118 * iPit, 50, 240)), 20
  aImp  mode mpulse(4.2, 0), limit(54 * iPit, 28, 130), 3.6
  iRumbleWeight = 9.5
  iImpactWeight = 1.6
  iOutputTrim   = 0.88
  aL    = tanh((aSubL * iRumbleWeight + aImp * iImpactWeight) * iStr) * iOutputTrim
  aR    = tanh((aSubR * iRumbleWeight + aImp * iImpactWeight) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemEarthBurst(aN1:a, aN2:a, iStr:i, iPit:i):(a, a, i)
  ; Earthquake: deep tectonic shockwave + fault slam
  iDur = 1.65
  aQ1  = butterhp(butterlp(aN1 * expseg(1, 0.07, 0.88, 1.25, 0.002), limit(115 * iPit, 52, 230)), 18)
  aQ2  = butterhp(butterlp(aN2 * expseg(0.01, 0.05, 0.92, 1.38, 0.002), limit(98 * iPit, 46, 210)), 18)
  aHit = mode(mpulse(5.2, 0), limit(46 * iPit, 26, 110), 3.8)
  iQuakeWeight  = 11.5
  iImpactWeight = 1.9
  iOutputTrim   = 0.95
  aL   = tanh((aQ1 * iQuakeWeight + aHit * iImpactWeight) * iStr) * iOutputTrim
  aR   = tanh((aQ2 * iQuakeWeight + aHit * iImpactWeight) * iStr) * iOutputTrim
  xout(aL, aR, iDur)
endop

opcode ElemEarthFlight(iPit:i, iOpen:i, iDet:i, iWh:i, kGust:k, kSweep:k):a
  ; Earth: basalt pulses and granular debris over a low drone.
  aStone dust2 1, 45 + 420 * iDet
  aRock mode aStone, max(36, (70 + 72 * iOpen) * iPit) * kSweep, 4.2
  aGrit mode aStone, (460 + 720 * iOpen) * iPit, 7
  aDrone poscil 0.16 * iWh, max(32, 40 * iPit)
  aBody = (aRock * 0.32 + aDrone) * (0.45 + kGust) + aGrit * iDet * 0.35
  xout(aBody)
endop

#endif
