; SPDX-License-Identifier: MIT
; Profiles, shared fracture voices, secondary impacts and generation-checked contexts.
#ifndef CSU_FRACTURES_UDO
#define CSU_FRACTURES_UDO ##

#include "Impacts.udo"
#include "Core/Spatial.udo"

; Physical failure modes (`iMode`):
;   0 = Brittle shatter & recursive fragment cascade (Wood, Glass, Stone, Ceramic, Granular, Cardboard, Ice)
;   1 = Ductile sheet buckling / bending plate (Metal)
;   2 = Sparse fibrous tear / rip (Leather, Fabric)
;   3 = Rigid brittle polymer whip snap + flying shell pieces (Plastic)
;   4 = Elastic pressurized pop / liquid burst (Rubber, Water)

opcode FractureMaterialProfile(iMat:i):FractureMaterial
  iM = limit(round(iMat), 0, 12)
  if iM == 0 then
    iP:FractureMaterial = MetalFractureProfile()
  elseif iM == 1 then
    iP:FractureMaterial = WoodFractureProfile()
  elseif iM == 2 then
    iP:FractureMaterial = GlassFractureProfile()
  elseif iM == 3 then
    iP:FractureMaterial = StoneFractureProfile()
  elseif iM == 4 then
    iP:FractureMaterial = PlasticFractureProfile()
  elseif iM == 5 then
    iP:FractureMaterial = LeatherFractureProfile()
  elseif iM == 6 then
    iP:FractureMaterial = CeramicFractureProfile()
  elseif iM == 7 then
    iP:FractureMaterial = RubberFractureProfile()
  elseif iM == 8 then
    iP:FractureMaterial = GranularFractureProfile()
  elseif iM == 9 then
    iP:FractureMaterial = CardboardFractureProfile()
  elseif iM == 10 then
    iP:FractureMaterial = FabricFractureProfile()
  elseif iM == 11 then
    iP:FractureMaterial = IceFractureProfile()
  else
    iP:FractureMaterial = WaterFractureProfile()
  endif
  xout(iP)
endop

; Reference shard tunings for IDs 0..6. FractureRatios maps the full material catalogue.
opcode MatRatios, i[], i
  iMat xin
  if iMat == 0 then
    iR[] MetalRatios
  elseif iMat == 1 then
    iR[] WoodShardRatios
  elseif iMat == 2 then
    iR[] GlassShardRatios
  elseif iMat == 3 then
    iR[] StoneShardRatios
  elseif iMat == 4 then
    iR[] PlasticShardRatios
  elseif iMat == 5 then
    iR[] LeatherShardRatios
  else
    iR[] CeramicShardRatios
  endif
  xout iR
endop

; -----------------------------------------------------------------------------
; FractureRatios
; Returns the modal frequency ratio array for `ModalBank4` across all 13 IDs.
; Delegates to `MatRatios` for 0..6 and maps 7..12 cleanly.
; -----------------------------------------------------------------------------
opcode FractureRatios(iMat:i):i[]
  iM = limit(round(iMat), 0, 12)
  if iM <= 6 then
    iR[] MatRatios iM
  elseif iM == 7 then
    ; Rubber: hollow elastic shell ratios
    iR[] RubberShardRatios
  elseif iM == 8 then
    ; Granular: stone-like irregular mineral grain ratios
    iR[] MatRatios 3
  elseif iM == 9 then
    ; Cardboard: soft woody panel ratios
    iR[] MatRatios 1
  elseif iM == 10 then
    ; Fabric: heavily damped fibrous ratios
    iR[] MatRatios 5
  elseif iM == 11 then
    ; Ice: crystalline ratios between glass and ceramic
    iR[] IceShardRatios
  else
    ; Water
    iR[] MatRatios 5
  endif
  xout(iR)
endop

; -----------------------------------------------------------------------------
; FractureRayleighClick
; Microsecond acoustic emission click of a crack propagating at Rayleigh wave
; speed (~3300 m/s in glass).
; -----------------------------------------------------------------------------
opcode FractureRayleighClick(iBaseF:i, iSize:i, iStiff:i, iAmp:i):a
  aNz  noise 1, 0
  aEnv expseg 1, 0.00022, 0.25, 0.0012, 0.001
  iFc  = limit(iBaseF * iStiff * 6.0 / max(iSize, 0.05), 400, sr * 0.40)
  aCrk butterbp aNz * aEnv, iFc, iFc * 0.70
  xout(aCrk * iAmp)
endop

; -----------------------------------------------------------------------------
; FractureDustCloud
; Two-layer decorrelated stereo micro-grain cloud (fine expelled particles +
; high-speed surface spall burst). Uses `noise` + `dust` for full stereo width
; and crisp ~170 ms exponential settle (zero lingering static pad).
; -----------------------------------------------------------------------------
opcode FractureDustCloud(iDen:i, iFc:i, iAmp:i, iDur:i):(a, a)
  iD   = max(0.08, iDur)
  aEd  expseg 1, 0.0010, 0.40, 0.020, 0.055, 0.150, 0.001
  aE1  linseg 0, 0.0025, 1, max(0.01, iD - 0.0025), 1
  aE1  = aE1 * aEd
  aE2  expseg 1, 0.0006, 0.30, 0.0075, 0.001

  aD1  dust 1, iDen
  aD2  dust 1, iDen
  aNb1 noise 1, 0
  aNb2 noise 1, 0
  aSp1 noise 1, 0
  aSp2 noise 1, 0

  ; Layer 1: high-speed surface spall burst (band-limited to keep low materials grounded).
  aSpL butterhp aSp1 * aE2, limit(iFc * 1.60, 600, sr * 0.42)
  aSpR butterhp aSp2 * aE2, limit(iFc * 1.75, 600, sr * 0.42)
  aSpL butterlp aSpL, limit(iFc * 9.0, 1200, sr * 0.42)
  aSpR butterlp aSpR, limit(iFc * 9.5, 1200, sr * 0.42)

  ; Layer 2: stereo Poisson micro-grain cloud body.
  aG1  butterbp (aD1 * 0.55 + aNb1) * aE1, iFc,        iFc * 1.10
  aG2  butterbp (aD2 * 0.55 + aNb2) * aE1, iFc * 1.15, iFc * 1.10
  aG1  butterhp aG1, limit(iFc * 0.40, 200, sr * 0.40)
  aG2  butterhp aG2, limit(iFc * 0.40, 200, sr * 0.40)

  xout((aG1 * 0.90 + aSpL * 0.50) * iAmp, (aG2 * 0.90 + aSpR * 0.50) * iAmp)
endop

; -----------------------------------------------------------------------------
; FractureGlassRain
; The debris rain that follows a glass break: Poisson contacts ring a detuned
; bank of high modes, so hundreds of small pieces per second land and settle
; without one voice each. `iDen` contacts per second at the start, centred on
; `iF0`, over `iSpread` octaves of scatter, thinning out across `iDur`.
; -----------------------------------------------------------------------------
opcode FractureGlassRain(iDen:i, iF0:i, iAmp:i, iDur:i, iSpread:i):(a, a)
  iD    = max(0.12, iDur)
  iDn   = max(iDen, 4)
  kDen  expseg iDn, iD * 0.45, iDn * 0.62, iD * 0.55, max(iDn * 0.09, 1)
  kEnv  expseg 1, iD * 0.52, 0.70, iD * 0.48, 0.055
  aT1   dust 1, kDen
  aT2   dust 1, kDen
  aL    = 0
  aR    = 0
  iV    = 0
  while iV < 6 do
    kJ1   randomi 1 / iSpread, iSpread, 48
    kJ2   randomi 1 / iSpread, iSpread, 52
    iFv   = iF0 * (1 + 0.42 * iV)
    ; A mode rings quieter the higher it sits, so each one carries its own weight.
    iGv   = iFv / 900
    aM1   mode aT1 * iGv, limit(iFv * kJ1, 200, sr * 0.44), 420 + 150 * iV
    aM2   mode aT2 * iGv, limit(iFv * kJ2, 200, sr * 0.44), 460 + 150 * iV
    aL    = aL + aM1
    aR    = aR + aM2
    iV    += 1
  od
  ; The contact noise of each piece, kept in the register of the rings so a landing
  ; reads as glass touching glass and not as a hiss.
  aN1   butterhp aT1 * 0.50, limit(iF0 * 1.6, 500, sr * 0.40)
  aN2   butterhp aT2 * 0.50, limit(iF0 * 1.7, 500, sr * 0.40)
  aN1   butterlp aN1, limit(iF0 * 3.6, 2000, sr * 0.23)
  aN2   butterlp aN2, limit(iF0 * 3.8, 2000, sr * 0.23)
  xout((aL * 11.0 + aN1) * iAmp * kEnv, (aR * 11.0 + aN2) * iAmp * kEnv)
endop

; -----------------------------------------------------------------------------
; FractureShard
; Single Rayleigh-damped `ModalBank4` fragment voice with material-tailored
; contact transient and floor-hardness coupling (`iFloorHard` 0.05..1.0).
; Returns `(aDry, iDur)` so the calling instrument sets `p3 = iDur` cleanly.
; -----------------------------------------------------------------------------
opcode FractureShard(iMat:i, iBaseF:i, iSize:i, iOrigSize:i, iAmp:i, iBright:i, iGen:i, iBounceNum:i, iFloorHard:i):(a, i)
  iM:FractureMaterial = FractureMaterialProfile(iMat)
  iFH      = limit(iFloorHard, 0.05, 1.0)
  ; Soft floors (carpet/cloth) increase contact damping and soften contact stiffness.
  iFlDamp  = (iBounceNum > 0 ? (1.0 + 2.4 * ((1 - iFH) ^ 1.5)) : 1.0)
  iFlStiff = (iBounceNum > 0 ? (0.35 + 0.65 * iFH) : 1.0)

  ; Flat plastic pieces land on different edges per bounce -> wider pitch scatter.
  ; Sheet shards are all different sizes and none of them matches another: a wide
  ; scatter keeps two pieces from landing on the same note and beating against it.
  iDetSpan = (iMat == 2 && iOrigSize > 0.72 ? 0.17 : (iMat == 4 && iBounceNum > 0 ? 0.14 : 0.0675))
  iDet     random 1 - iDetSpan, 1 + iDetSpan
  iJit     random 0.86, 1.14
  iAl      = (iM.iAlpha + iM.iAcont / max(iSize, 0.02)) * iFlDamp
  iBt      = iM.iBeta * iFlDamp
  iWx      = iM.iWexp
  iInh     = limit(iM.iInh * iJit, 0.20, 1.60)
  iFloor     = (iGen > 0 ? 1.15 : 1.0)
  ; When a hollow glass bottle/tumbler shatters, open shards lose the low intact
  ; cavity resonance and ring strictly in the crisp crystalline band (>=1.18 kHz).
  ; For large heavy glass sheets (WindowPane, iOrigSize > 0.72), big falling pane
  ; chunks keep weighty glass-plate body (>=760 Hz) while smaller shards shimmer high.
  ; A vessel's shards ring above the vessel they came from, and how far above follows
  ; it: a bottle gives weighty chunks where a flute gives splinters. A sheet is a
  ; different case, its shards are thin and crystalline whatever the sheet's own note.
  iGlassMinF = (iOrigSize > 0.72 \
                ? (iSize > iOrigSize * 0.42 ? 760 : 1180) \
                : max(iBaseF * 1.75, 700))
  iEffBaseF  = (iMat == 2 ? max(iBaseF, iGlassMinF) : iBaseF)
  ; A metal scrap radiates the plate modes of what it was cut from, so its pitch rises
  ; with the root of the size ratio and stops at 900 Hz: past that a scrap reads as a
  ; chime among clanks. Brittle shards keep the full ratio, where shimmer belongs.
  iSizeRatio = iOrigSize / max(iSize, 0.004)
  iSizeRise  = (iMat == 0 ? iSizeRatio ^ 0.28 : iSizeRatio)
  ; Past 9 kHz the modal weight has already gone to zero, so a splinter pinned at the
  ; Nyquist ceiling is a voice that plays nothing. A sheet's splinters stop where they
  ; still ring, each at its own ceiling so they do not pile onto one note.
  iF0Cap     = (iMat == 0 ? 900 \
                : (iMat == 2 && iOrigSize > 0.72 ? random:i(7200, 9600) : sr * 0.40))
  iF0Raw     = min(max(iEffBaseF * iDet * iSizeRise, iEffBaseF * iFloor), iF0Cap)
  iF0        = min(iF0Raw, sr * 0.40)
  ; A splinter small enough to ring past ~9 kHz has no audible modal response left: it
  ; lands as a contact click, and the transient below is that click. The modal weight
  ; falls as the square of how far past that band the fundamental lands, so the splinter
  ; cloud fades into the dust instead of becoming a chorus at the band limit.
  iRings     = limit((9000 / iF0Raw) ^ 2, 0, 1)
  iDec0    = iAl + iBt * (6.28318 * iF0) * (6.28318 * iF0)
  iDur     = limit(13.8 / max(iDec0, 1.0) * 1.25, 0.022, 1.40)

  iRat[]   FractureRatios iMat
  iPos     random 0.10, 0.90
  aExc     mpulse iAmp, 0
  aSum     ModalBank4 aExc, iF0, iRat, iInh, iAl, iBt, iWx, iBright, iPos
  aSum     = aSum * iRings

  ; Contact transient tailored by material rigidity and chunk weight.
  aNz      noise 1, 0
  aDry     init 0
  if iMat == 4 then
    ; Rigid plastic: ultra-short dry clack (0.2..1.8 ms) + hollow shell body.
    aEz  expseg 1, 0.00022, 0.35, 0.0018, 0.001
    iFk  = limit(iBaseF * (2.6 + 1.2 / max(iSize, 0.08)) * random:i(0.75, 1.35) * iFlStiff, 900, sr * 0.38)
    aImp butterbp (aNz * aEz + aExc * 0.12), iFk, iFk * 1.15
    aDry = aSum * 1.05 + aImp * iAmp * 0.65
  elseif (iMat == 3 || iMat == 8) && iSize > iOrigSize * 0.42 then
    ; Heavy stone / granular chunks: low-end ground thud (<260 Hz) + rocky grit.
    aEz    expseg 1, 0.0005, 0.35, 0.006, 0.001
    aThudE expseg 1, 0.004, 0.45, 0.028, 0.001
    aThud  butterlp aNz * aThudE, limit(iBaseF * 1.5, 90, 260)
    iFk    = limit(iBaseF * iM.iStiff * iFlStiff * (0.8 + 1.6 / max(iSize, 0.02)), 200, sr * 0.40)
    aImp   butterbp aNz * aEz, iFk, iFk * 0.80
    aDry   = aSum * 1.00 + aImp * iAmp * 0.28 + aThud * iAmp * 0.85
  else
    aEz  expseg 1, 0.00035, 0.28, 0.0035, 0.001
    iFk  = limit(iBaseF * iM.iStiff * iFlStiff * (0.8 + 1.6 / max(iSize, 0.02)), 200, sr * 0.40)
    aImp butterbp aNz * aEz, iFk, iFk * 0.80
    aDry = aSum * 0.90 + aImp * iAmp * 0.25
  endif

  xout(aDry, iDur)
endop

; -----------------------------------------------------------------------------
; FractureFibreTear
; Sparse discrete accelerating leather/fabric rip + warm initial slap.
; Zero continuous noise bed between bursts; organic `rspline` clumping.
; -----------------------------------------------------------------------------
opcode FractureFibreTear(iMat:i, iBaseF:i, iVel:i, iAmpSlap:i, iAmpTear:i, iLen:i, iHasTear:i, iRateIn:i, iRiseIn:i, iToneIn:i, iStiff:i, iShearIn:i):(a, a)
  iM:FractureMaterial = FractureMaterialProfile(iMat)

  ; Warm initial slap/thud (audible even on softer sub-tear blows).
  aNslap noise 1, 0
  aEslap expseg 1, 0.003, 0.45, 0.022, 0.001
  aSlapL butterbp aNslap * aEslap, limit(iBaseF * 1.35, 130, 520), limit(iBaseF * 1.10, 110, 420)
  aSlapM butterbp aNslap * aEslap, limit(iBaseF * 3.20, 300, 1200), limit(iBaseF * 2.20, 220, 900)
  aSlap  = (aSlapL * 1.40 + aSlapM * 0.55) * iAmpSlap

  if iHasTear == 0 then
    xout(aSlap, aSlap)
  else
    iRate = limit(iRateIn * iM.iTearRate, 8, 600)
    iFt   = limit(iBaseF * iToneIn * iM.iTearTone * 0.78 * (0.55 + 0.45 * iStiff), 520, sr * 0.34)
    iRise = limit(iRiseIn, 1, 8)

    kProg    linseg 0, iLen, 1, 0.07, 1
    kRate    = iRate * (0.45 + (iRise - 0.45) * (kProg ^ 1.55))
    kEnv     linseg 0, 0.012, 0.72, iLen * 0.28, 0.85, iLen * 0.54, 1.0, iLen * 0.18, 0.001, 0.06, 0
    kCatch1  rspline 0.05, 1.65,  5, 14
    kCatch2  rspline 0.20, 1.40, 13, 28
    kStrut   = kCatch1 * kCatch2
    kStrut   = (kStrut == kStrut ? limit(kStrut, 0.02, 1.75) : 1)
    kRateEff = limit(kRate * kStrut, 6, 900)

    kGrainH  randomh 0.40, 1.70, min(kRateEff * 3.0, 2400)
    aImpC    dust kGrainH,        kRateEff
    aImpS    dust kGrainH * 0.65, kRateEff * 0.45
    kWinMod  rspline 0.68, 1.35, 6, 17
    kWinMod  = (kWinMod == kWinMod ? kWinMod : 1)
    kWinHz   = limit((105 + 125 * kProg) * kWinMod, 75, 290)
    aW1      tone tone(aImpC, kWinHz), kWinHz
    aW2      tone tone(aImpS, kWinHz * 1.18), kWinHz * 1.18
    aModL    = tanh(limit((aW1 * 0.80 + aW2 * 0.35) * 48, 0, 8))
    aModR    = tanh(limit((aW1 * 0.80 - aW2 * 0.20 + abs(aW2) * 0.35) * 48, 0, 8))

    aCreak mode aImpC, limit(iBaseF * (1.85 + 0.95 * kProg), 160, 720), 2.8
    aN1    noise 1, 0
    aN2    noise 1, 0
    aNlow  noise 1, 0
    kFbody = limit(iBaseF * (1.55 + 0.75 * kProg), 140, 720)
    aBody  butterbp aNlow * (0.04 * kStrut + (aModL + aModR) * 0.55), kFbody, kFbody * 0.85

    kFrip  = limit(iFt * (0.78 + 0.46 * kProg), 460, sr * 0.35)
    aRipL  butterbp aN1 * aModL, kFrip,        kFrip * 1.05
    aRipR  butterbp aN2 * aModR, kFrip * 1.05, kFrip * 1.05
    kFhi   = limit(kFrip * 1.75, 1000, min(4600, sr * 0.35))
    aHiL   butterbp aN1 * aModL, kFhi,        kFhi * 0.75
    aHiR   butterbp aN2 * aModR, kFhi * 1.04, kFhi * 0.75

    ; Shape the sandpaper sound with the tear rhythm and use the default damping.
    if iMat == 10 then
      iFabCrisp = limit((iToneIn - 6.0) / 14.0, 0.0, 1.0)
      aSpRawL   sandpaper 1.15, 0.015
      aSpRawR   sandpaper 1.15, 0.019
      kFsp      = limit((1450 + 2800 * iFabCrisp) * (0.85 + 0.38 * kProg), 900, min(6400, sr * 0.36))
      aSpL      butterbp aSpRawL * (0.28 + 0.95 * aModL), kFsp,        kFsp * 0.95
      aSpR      butterbp aSpRawR * (0.28 + 0.95 * aModR), kFsp * 1.06, kFsp * 0.95
      iSpGain   = 1.20 + 1.45 * iFabCrisp
      aRipL     = aRipL * (0.85 + 0.35 * iFabCrisp) + aSpL * iSpGain
      aRipR     = aRipR * (0.85 + 0.35 * iFabCrisp) + aSpR * iSpGain
      aHiL      = aHiL  * (0.45 + 0.95 * iFabCrisp)
      aHiR      = aHiR  * (0.45 + 0.95 * iFabCrisp)
      aBody     = aBody * (1.35 - 0.65 * iFabCrisp)
    endif

    iWshr  = iM.iShear * limit(iShearIn, 0, 2) / (0.35 + limit(iVel / 6, 0.08, 2))
    aCoreL = (aRipL * 1.52 + aHiL * (0.34 + 0.18 * kProg) + aBody * (0.86 + 0.42 * iWshr) + aCreak * 0.48) * kEnv * iAmpTear
    aCoreR = (aRipR * 1.52 + aHiR * (0.34 + 0.18 * kProg) + aBody * (0.86 + 0.42 * iWshr) + aCreak * 0.48) * kEnv * iAmpTear

    iLthLp = (iMat == 10 ? limit(1650 + 300 * iToneIn, 1800, 7400) : limit(1850 + 115 * iToneIn, 1800, 6800))
    iTearDrive = 1.55
    iTearTrim  = 0.84
    aT1    = butterlp(tanh(aCoreL * iTearDrive) * iTearTrim, iLthLp) + aSlap
    aT2    = butterlp(tanh(aCoreR * iTearDrive) * iTearTrim, iLthLp) + aSlap
    xout(aT1, aT2)
  endif
endop

; -----------------------------------------------------------------------------
; FractureElasticBurst
; Pressurized elastic pop (Rubber) or bursting fluid dispersion (Water).
; -----------------------------------------------------------------------------
opcode FractureElasticBurst(iMat:i, iBaseF:i, iAmp:i, iBright:i):a
  aN1    noise 1, 0
  aPopE  expseg 1, 0.0012, 0.52, 0.015, 0.018, 0.055, 0.0005
  aPopF  expseg limit(iBaseF * 2.5, 160, 1400), 0.018, limit(iBaseF * 0.72, 60, 480), 0.05, 55
  aPop   poscil aPopE * 0.78, aPopF
  aBurst butterbp aN1 * aPopE, limit(1400 + 2200 * iBright, 900, 4800), 2200
  aOut   = (iMat == 12 ? (aPop * 0.45 + aBurst * 1.15) : (aPop * 0.90 + aBurst * 0.85))
  iBurstDrive = 1.40
  iBurstTrim  = 0.85
  xout(tanh(aOut * iAmp * iBurstDrive) * iBurstTrim)
endop

; -----------------------------------------------------------------------------
; FracturePieceImpact
; Material-coherent falling/bouncing fracture fragment powered directly by
; `Shared/UDOs/Impacts.udo` (`PairContact` + `PairResponse`).
; Derives a physically scaled `ShardBody` from the intact object (`iOrig`) and
; collides it against the real `iFloor` body so broken planks, stones, metal
; scraps, ceramic potsherds, plastic shells, and ice chunks share the exact
; acoustic identity of Material Impacts on whatever floor material is active.
; Returns `(aPiece, aFloor, iDur)` so callers can mix both or mute/solo either body.
; -----------------------------------------------------------------------------
opcode FracturePieceImpact(iMat:i, iOrig:ImpactBody, iFloor:ImpactBody, iForce:i, iSizeFrac:i, iBounceNum:i):(a, a, i)
  iM  = limit(round(iMat), 0, 12)
  iSF = limit(iSizeFrac, 0.08, 1.0)

  ; Material-specific geometry scaling:
  ; - Wood planks / stone blocks keep thickness as they break -> gentler pitch rise.
  ; - Ice chunks near 0 C are viscoelastically damped -> dull cold clack, never glassy.
  ; - Metal scraps / glass shards scale steeper with smaller cross-section.
  if iM == 1 then
    ; Detached wooden planks/blocks keep real board mass & thickness -> gentle pitch rise
    ; so broken halves/planks sound substantial and full-bodied, never like tiny twigs.
    iPitExp = 0.28
    iPitMax = 1050
    iDecExp = 0.35
    iDecMax = 0.28
    iDetSp  = (iBounceNum > 0 ? 0.14 : 0.08)
  elseif iM == 9 then
    ; Cardboard flaps/torn panels land as soft, heavily damped hollow paper flops.
    iPitExp = 0.32
    iPitMax = 680
    iDecExp = 0.45
    iDecMax = 0.13
    iDetSp  = 0.14
  elseif iM == 2 then
    ; Open glass shards lose intact bottle/tumbler/pane low cavity resonance and
    ; clink sharply in the crisp crystalline band (>=1.18 kHz) with tight floor damping.
    iPitExp = 0.72
    iPitMax = 6800
    iDecExp = 0.65
    iDecMax = 0.36
    iDetSp  = 0.11
  elseif iM == 3 || iM == 8 then
    iPitExp = 0.54
    iPitMax = 1650
    iDecExp = 0.48
    iDecMax = 0.26
    iDetSp  = 0.10
  elseif iM == 11 then
    ; Small ice cubes/icicles keep crisp cold clinks; heavy ice slabs stay weighty chunks.
    iPitExp = (iOrig.iPitch >= 700 ? 0.52 : 0.46)
    iPitMax = (iOrig.iPitch >= 700 ? 2800 : 1220)
    iDecExp = 0.45
    iDecMax = 0.092
    iDetSp  = 0.12
  elseif iM == 0 then
    ; Shorten the metal ring as bounces get closer together.
    iPitExp = 0.20
    iPitMax = 850
    iDecExp = 0.65
    iDecMax = (iSF > 0.38 ? 0.28 : 0.16)
    iDetSp  = (iBounceNum > 0 ? 0.14 : 0.10)
  elseif iM == 4 then
    iPitExp = 0.58
    iPitMax = 2500
    iDecExp = 0.48
    iDecMax = 0.28
    iDetSp  = (iBounceNum > 0 ? 0.16 : 0.09)
  else
    iPitExp = 0.78
    iPitMax = 5200
    iDecExp = 0.62
    iDecMax = 0.52
    iDetSp  = 0.08
  endif

  iDet    random 1 - iDetSp, 1 + iDetSp
  ; Anchor detached pieces into physically realistic pitch ranges for Metal, Wood, and Glass.
  if iM == 0 then
    iBaseP = max(iOrig.iPitch, 110)
  elseif iM == 1 then
    ; Keep detached planks from heavy crates/doors deep and weighty instead of pitching
    ; them up into tiny twigs; small sticks keep their natural crisp register.
    iBaseP = (iOrig.iMass >= 0.50 ? max(iOrig.iPitch * 1.15, 92) : iOrig.iPitch)
  elseif iM == 2 then
    iGlassFloor = (iOrig.iMass >= 1.5 && iSF >= 0.42 ? 740 : 1180)
    iBaseP = max(iOrig.iPitch * 2.15, iGlassFloor)
  else
    iBaseP = iOrig.iPitch
  endif
  iPitch  = limit(iBaseP * (iSF ^ -iPitExp) * iDet, 75, iPitMax)
  ; Floor-resting pieces damp progressively faster as bounce height shrinks.
  iBounceDamp = (iM == 0 ? (0.72 ^ iBounceNum) : (iM == 2 ? (0.80 ^ iBounceNum) : (iM == 1 || iM == 9 ? (0.82 ^ iBounceNum) : 1.0)))
  iDecay  = limit(iOrig.iDecay * (iSF ^ iDecExp) * iBounceDamp, 0.022, iDecMax)
  iBright = (iM == 11 ? min(iOrig.iBright, 0.70) : (iM == 1 ? limit(iOrig.iBright + 0.12, 0.25, 0.78) : iOrig.iBright))
  iMass   = max(0.035, iOrig.iMass * (iSF ^ 2.15))
  iHard   = iOrig.iHard
  iGrain  = (iM == 11 ? max(iOrig.iGrain, 0.58) : (iM == 0 ? max(iOrig.iGrain, 0.22) : iOrig.iGrain))
  ; Calibrate piece level so detached planks/chunks remain clearly audible on bounce
  ; without getting buried beneath the initial fracture crack.
  iMatMakeup = (iM == 2 ? 2.60 : (iM == 6 ? 2.10 : (iM == 1 ? 1.35 : (iM == 3 || iM == 8 ? 1.85 : (iM == 11 ? 1.75 : (iM == 0 ? 1.25 : 1.30))))))
  iLevel  = iOrig.iLevel * iMatMakeup * limit(0.55 + 0.55 * (iSF ^ 0.35), 0.50, 1.20)

  iShard:ImpactBody init iOrig.response, iPitch, iDecay, iBright, iMass, iHard, iGrain, iLevel

  ; Ice & metal fragments skid/roll slightly on floor bounces; wooden planks tumble cleanly.
  if iM == 11 then
    iSlip random 0.12, 0.36
  elseif iM == 0 then
    iSlip random 0.08, 0.30
  elseif iM == 1 then
    iSlip random 0.03, 0.14
  elseif iBounceNum > 0 then
    iSlip random 0.04, 0.20
  else
    iSlip random 0.02, 0.12
  endif
  iArea   = (iM == 1 ? limit(0.18 + 0.28 * iSF, 0.16, 0.48) : limit(0.10 + 0.32 * iSF, 0.08, 0.55))
  ; Wooden boards resonate most clearly away from clamped ends; metal hardware hits edges.
  iPosA   = (iM == 0 ? random:i(0.10, 0.48) : (iM == 1 ? random:i(0.48, 0.92) : random:i(0.18, 0.88)))
  iPosB   random 0.30, 0.80
  iHit:ImpactEvent init limit(iForce, 0.05, 1.0), iSlip, iArea, iPosA, iPosB, 1.0, 0.0

  ; Use the same contact pulse for the fragment and the landing surface.
  ; Only the fragment needs a full modal bank. Two modes colour the surface response.
  aDrive, iPatch PairContact iShard, iFloor, iHit
  aPiece PairResponse aDrive, iShard, iPosA, iPatch

  ; Large planks add a low thump and the slap of a broad face landing.
  if iM == 1 && iOrig.iMass >= 0.40 && iSF >= 0.36 then
    iWwt   = limit(0.38 + 0.30 * log(1 + iOrig.iMass * iSF), 0.38, 1.05) * iOrig.iLevel * 0.42
    aThud  butterlp aDrive, limit(iPitch * 1.45, 115, 240)
    aSlap  butterbp aDrive, limit(iPitch * 5.2, 520, 1450), limit(iPitch * 4.0, 420, 1100)
    aPiece = aPiece + (aThud * 1.65 + aSlap * 0.55) * iWwt
  endif

  iFlPit = limit(iFloor.iPitch, 65, 950)
  iFlQ   = limit(1.8 + 4.8 * iFloor.iHard, 1.8, 7.5)
  aFlr1  mode aDrive, iFlPit, iFlQ
  aFlr2  mode aDrive, limit(iFlPit * 2.38, 160, 2600), iFlQ * 1.15
  aFlrLP butterlp aDrive, limit(240 + 1800 * iFloor.iHard, 220, 2400)
  iFlW   = limit((0.20 + 0.35 * (iSF ^ 0.55)) * iFloor.iLevel * (0.35 + 0.65 * iFloor.iHard), 0.08, 0.65)
  iSurfaceBodyWeight = 0.42
  iSurfaceEdgeWeight = 0.26
  iSurfaceThudWeight = 0.55
  aFlr   = (aFlr1 * iSurfaceBodyWeight + aFlr2 * iSurfaceEdgeWeight + aFlrLP * iSurfaceThudWeight) * iFlW

  iDur   = limit(0.08 + 0.16 * iSlip + 1.20 * iDecay, 0.09, 0.95)
  aFade  linseg 1, max(0.02, iDur - 0.012), 1, 0.012, 0
  xout(aPiece * aFade, aFlr * aFade, iDur)
endop

; -----------------------------------------------------------------------------
; Generation-Checked Fracture Context Store (64 simultaneous fracture slots)
; Shared by BreakingObjects.csd and MaterialImpacts.csd so deferred bounce and
; recursive re-break voices cannot read overwritten data from another fracture:
;   - `StoreFracCtx` returns `(iCtx, iCtxGen)` with a monotonic generation token.
;   - `CheckFracCtx(iCtx, iCtxGen)` returns 1 only while slot `iCtx` still holds
;     that exact fracture's generation; otherwise callers fall back cleanly to
;     the self-contained `FractureShard` p-field profile (zero cross-contamination).
; -----------------------------------------------------------------------------
giFracCtxSlots = 64
giFracCtxWr    init 0
giFracCtxSeq   init 0
giFracCtx      ftgen 0, 0, 1024, -2, 0
giFracCtxGen   ftgen 0, 0,   64, -2, 0

opcode StoreFracCtx(iM0:i, iM1:i, iM2:i, iM3:i, iM4:i, iM5:i, iM6:i, iM7:i, \
                    iF0:i, iF1:i, iF2:i, iF3:i, iF4:i, iF5:i, iF6:i, iF7:i):(i, i)
  iCtx = giFracCtxWr % giFracCtxSlots
  giFracCtxWr  += 1
  giFracCtxSeq += 1
  iGen = giFracCtxSeq
  tableiw iGen, iCtx, giFracCtxGen
  iOff = iCtx * 16
  tableiw iM0, iOff +  0, giFracCtx
  tableiw iM1, iOff +  1, giFracCtx
  tableiw iM2, iOff +  2, giFracCtx
  tableiw iM3, iOff +  3, giFracCtx
  tableiw iM4, iOff +  4, giFracCtx
  tableiw iM5, iOff +  5, giFracCtx
  tableiw iM6, iOff +  6, giFracCtx
  tableiw iM7, iOff +  7, giFracCtx
  tableiw iF0, iOff +  8, giFracCtx
  tableiw iF1, iOff +  9, giFracCtx
  tableiw iF2, iOff + 10, giFracCtx
  tableiw iF3, iOff + 11, giFracCtx
  tableiw iF4, iOff + 12, giFracCtx
  tableiw iF5, iOff + 13, giFracCtx
  tableiw iF6, iOff + 14, giFracCtx
  tableiw iF7, iOff + 15, giFracCtx
  xout(iCtx, iGen)
endop

opcode CheckFracCtx(iCtx:i, iCtxGen:i):i
  iOk = 0
  if iCtx >= 0 && iCtx < giFracCtxSlots && iCtxGen > 0 then
    if tab_i(iCtx, giFracCtxGen) == iCtxGen then
      iOk = 1
    endif
  endif
  xout(iOk)
endop

opcode LoadFracCtx(iCtx:i):(ImpactBody, ImpactBody)
  iOff = (limit(int(iCtx), 0, giFracCtxSlots - 1)) * 16
  iA:ImpactBody = MakeImpactBody( \
    tab_i(iOff + 0, giFracCtx), tab_i(iOff + 1, giFracCtx), tab_i(iOff + 2, giFracCtx), tab_i(iOff + 3, giFracCtx), \
    tab_i(iOff + 4, giFracCtx), tab_i(iOff + 5, giFracCtx), tab_i(iOff + 6, giFracCtx), tab_i(iOff + 7, giFracCtx))
  iB:ImpactBody = MakeImpactBody( \
    tab_i(iOff + 8, giFracCtx), tab_i(iOff + 9, giFracCtx), tab_i(iOff + 10, giFracCtx), tab_i(iOff + 11, giFracCtx), \
    tab_i(iOff + 12, giFracCtx), tab_i(iOff + 13, giFracCtx), tab_i(iOff + 14, giFracCtx), tab_i(iOff + 15, giFracCtx))
  xout(iA, iB)
endop

opcode LoadFracCtxRaw(iCtx:i, iField:i):i
  iOff = (limit(int(iCtx), 0, giFracCtxSlots - 1)) * 16 + limit(int(iField), 0, 15)
  xout(tab_i(iOff, giFracCtx))
endop

#endif
