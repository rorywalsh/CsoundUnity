<Cabbage>
{
  "widgets": [
    {"type":"form","caption":"Breaking Objects","size":{"width":556,"height":600}},
    {"type":"comboBox","id":"materialA","bounds":{"left":12,"top":12,"width":260,"height":30},"items":["Object   Metal","Object   Wood","Object   Glass","Object   Stone","Object   Plastic","Object   Leather","Object   Ceramic","Object   Rubber","Object   Granular (Dirt/Gravel)","Object   Cardboard","Object   Fabric / Foliage","Object   Ice","Object   Water"],"caption":"Material of the object that breaks. The scene picker filters out unbreakable profiles.",
      "channels":[{"id":"materialA","event":"valueChanged","range":{"defaultValue":2}}]},
    {"type":"comboBox","id":"materialB","bounds":{"left":284,"top":12,"width":260,"height":30},"items":["Surface   Metal","Surface   Wood","Surface   Glass","Surface   Stone","Surface   Plastic","Surface   Leather","Surface   Ceramic","Surface   Rubber","Surface   Granular (Dirt/Gravel)","Surface   Cardboard","Surface   Fabric / Foliage","Surface   Ice","Surface   Water"],"caption":"What the object hits and where the pieces land. This surface stays intact.",
      "channels":[{"id":"materialB","event":"valueChanged","range":{"defaultValue":3}}]},

    {"type":"horizontalSlider","id":"pitchA","bounds":{"left":12,"top":56,"width":260,"height":20},"label":{"text":"Object Pitch (Hz)"},"caption":"Fundamental modal frequency of the intact object (larger objects sound lower).",
      "channels":[{"id":"pitchA","event":"valueChanged","range":{"min":40,"max":2500,"defaultValue":760,"skew":0.45,"increment":1}}]},
    {"type":"horizontalSlider","id":"decayA","bounds":{"left":12,"top":90,"width":260,"height":20},"label":{"text":"Object Ring (s)"},"caption":"Nominal T60 ringing time of the intact object in seconds.",
      "channels":[{"id":"decayA","event":"valueChanged","range":{"min":0.02,"max":6.0,"defaultValue":0.42,"skew":0.45,"increment":0.005}}]},
    {"type":"horizontalSlider","id":"brightA","bounds":{"left":12,"top":124,"width":260,"height":20},"label":{"text":"Object Brightness"},"caption":"Spectral tilt of the object and its shards (0 = warm, 1 = bright).",
      "channels":[{"id":"brightA","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.78,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"massA","bounds":{"left":12,"top":158,"width":260,"height":20},"label":{"text":"Object Mass (kg)"},"caption":"Physical mass of the intact object in kg.",
      "channels":[{"id":"massA","event":"valueChanged","range":{"min":0.02,"max":30,"defaultValue":0.48,"skew":0.35,"increment":0.005}}]},
    {"type":"horizontalSlider","id":"hardA","bounds":{"left":12,"top":192,"width":260,"height":20},"label":{"text":"Object Hardness"},"caption":"Surface rigidity of the object (0.05 = yielding, 1 = rigid).",
      "channels":[{"id":"hardA","event":"valueChanged","range":{"min":0.05,"max":1,"defaultValue":0.96,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"grainA","bounds":{"left":12,"top":226,"width":260,"height":20},"label":{"text":"Object Grain"},"caption":"Surface micro-roughness of the object.",
      "channels":[{"id":"grainA","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.04,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"levelA","bounds":{"left":12,"top":260,"width":260,"height":20},"label":{"text":"Object Level"},"caption":"Linear output trim for the object and its fragments.",
      "channels":[{"id":"levelA","event":"valueChanged","range":{"min":0,"max":3,"defaultValue":1.65,"skew":1,"increment":0.01}}]},

    {"type":"horizontalSlider","id":"pitchB","bounds":{"left":284,"top":56,"width":260,"height":20},"label":{"text":"Surface Pitch (Hz)"},"caption":"Base pitch of the surface when struck.",
      "channels":[{"id":"pitchB","event":"valueChanged","range":{"min":40,"max":2500,"defaultValue":165,"skew":0.45,"increment":1}}]},
    {"type":"horizontalSlider","id":"decayB","bounds":{"left":284,"top":90,"width":260,"height":20},"label":{"text":"Surface Ring (s)"},"caption":"Time for the surface sound to decay by 60 dB.",
      "channels":[{"id":"decayB","event":"valueChanged","range":{"min":0.02,"max":6.0,"defaultValue":0.092,"skew":0.45,"increment":0.005}}]},
    {"type":"horizontalSlider","id":"brightB","bounds":{"left":284,"top":124,"width":260,"height":20},"label":{"text":"Surface Brightness"},"caption":"Raise this for a brighter surface sound.",
      "channels":[{"id":"brightB","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.64,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"massB","bounds":{"left":284,"top":158,"width":260,"height":20},"label":{"text":"Surface Mass (kg)"},"caption":"Effective mass of the surface in kilograms.",
      "channels":[{"id":"massB","event":"valueChanged","range":{"min":0.02,"max":30,"defaultValue":24.0,"skew":0.35,"increment":0.005}}]},
    {"type":"horizontalSlider","id":"hardB","bounds":{"left":284,"top":192,"width":260,"height":20},"label":{"text":"Surface Hardness"},"caption":"Pieces bounce more on a hard surface like stone and settle faster on carpet.",
      "channels":[{"id":"hardB","event":"valueChanged","range":{"min":0.05,"max":1,"defaultValue":0.90,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"grainB","bounds":{"left":284,"top":226,"width":260,"height":20},"label":{"text":"Surface Grain"},"caption":"How rough the surface sounds on contact.",
      "channels":[{"id":"grainB","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.58,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"levelB","bounds":{"left":284,"top":260,"width":260,"height":20},"label":{"text":"Surface Level"},"caption":"Volume of the surface response.",
      "channels":[{"id":"levelB","event":"valueChanged","range":{"min":0,"max":3,"defaultValue":1.0,"skew":1,"increment":0.01}}]},

    {"type":"horizontalSlider","id":"force","bounds":{"left":12,"top":306,"width":260,"height":20},"label":{"text":"Force"},"caption":"Breaking impact intensity (0.1..1.0).",
      "channels":[{"id":"force","event":"valueChanged","range":{"min":0.1,"max":1,"defaultValue":0.88,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"frangibility","bounds":{"left":284,"top":306,"width":260,"height":20},"label":{"text":"Frangibility"},"caption":"Fragmentation multiplier (scales shard count and dust density).",
      "channels":[{"id":"frangibility","event":"valueChanged","range":{"min":0.2,"max":2.2,"defaultValue":1.0,"skew":1,"increment":0.05}}]},
    {"type":"horizontalSlider","id":"height","bounds":{"left":12,"top":340,"width":260,"height":20},"label":{"text":"Drop Height (m)"},"caption":"Fall height / energy multiplier in meters.",
      "channels":[{"id":"height","event":"valueChanged","range":{"min":0.15,"max":2.5,"defaultValue":0.75,"skew":0.7,"increment":0.05}}]},
    {"type":"horizontalSlider","id":"outputGain","bounds":{"left":12,"top":374,"width":260,"height":20},"label":{"text":"Output gain (dB)"},"caption":"Master 2D audition gain in dB (0 dB = unity, -24 dB = mute).",
      "channels":[{"id":"outputGain","event":"valueChanged","range":{"min":-24,"max":12,"defaultValue":0,"skew":1,"increment":0.5}}]},
    {"type":"comboBox","id":"listen","bounds":{"left":284,"top":368,"width":260,"height":30},"items":["Listen   Both (Object + Surface)","Listen   Object only","Listen   Surface only"],"caption":"Hear both sounds or isolate one. Surface hardness still affects the bounces.",
      "channels":[{"id":"listen","event":"valueChanged","range":{"defaultValue":0}}]},

    {"type":"button","id":"break","bounds":{"left":12,"top":418,"width":260,"height":38},"label":{"text":"Break"},
      "channels":[{"id":"break","event":"valueChanged","range":{"defaultValue":0}}]},
    {"type":"button","id":"testImpact","bounds":{"left":284,"top":418,"width":260,"height":38},"label":{"text":"Test Impact (Intact)"},
      "channels":[{"id":"testImpact","event":"valueChanged","range":{"defaultValue":0}}]},
    {"type":"button","id":"impactToBreak","bounds":{"left":12,"top":464,"width":532,"height":38},"label":{"text":"Impact -> Break Progression"},
      "channels":[{"id":"impactToBreak","event":"valueChanged","range":{"defaultValue":0}}]}
  ],
  "pluginId": "Brk3"
}
</Cabbage>

<CsoundSynthesizer>
<CsOptions>
-n -d -m0
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT
; =============================================================================
; BreakingObjects.csd — Modular Physical Fracture Engine (Csound 7)
; =============================================================================
; Uses Shared/UDOs/Fractures.udo and the impact models in Shared/UDOs/Impacts.udo for:
;   - Material-specific fracture, bending, tearing and fragment bounces.
;   - Two-body impacts below the breaking threshold (instr 11).
;   - Fracture events (instr 20) shared with MaterialImpacts.csd.
;   - Compact fracture events (`instr 40`) and voice reset (`instr 97`).
; =============================================================================
ksmps  = 32
nchnls = 2
0dbfs  = 1
seed 0

#include "../Shared/UDOs/Fractures.udo"
#include "../Shared/UDOs/Core/SoftLimit.udo"

maxalloc 11, 32
maxalloc 20, 64
maxalloc 21, 16
maxalloc 22, 160
maxalloc 23, 16
maxalloc 24, 16
maxalloc 25, 24
maxalloc 26, 24
maxalloc 27, 16
maxalloc 28, 32

giOutCount = 8
giGcRef    = 300.0

; Global reset generation incremented by `instr 97` (preset switch / panic).
; Stored in a 1-slot GEN02 table (`giBreakGenTbl`) written at i-time by `instr 97`
; so EVERY running voice sees the increment on the very next k-block, fades out
; cleanly over 10 ms via `ResetGate`, and self-terminates in the instrument body
; (never calling `turnoff` from inside a UDO).
giBreakGen    init 0
giBreakGenTbl ftgen 0, 0, 4, -2, 0

opcode ResetGate(iMyGen:i):(a, k)
  kGain init 1
  kStop init 0
  kCurGen tab k(0), giBreakGenTbl
  if kCurGen != iMyGen then
    kGain = max(0, kGain - (1.0 / (0.010 * kr)))
    if kGain <= 0.0001 then
      kStop = 1
    endif
  endif
  xout(interp(kGain, 0, 0, 1), kStop)
endop

; Direct stereo, 3-zone spatial room buses (Near/Mid/Far), and 3D dry mono pool.
gaFL    init 0
gaFR    init 0
gaOut[] init giOutCount

; -----------------------------------------------------------------------------
; RouteMonoFrac: sends a mono source to dry 3D `gaOut[dest-1]` (dest 1..8)
; OR spatializes it in 2D stereo with ITD (dest == 0).
; -----------------------------------------------------------------------------
; Twelve sets of three pane collapse pitches, as multiples of the sheet's own
; fundamental. Each pitch sits at least 42 cents away from any simple ratio with
; that fundamental and with the other two, so a pane never comes down singing a
; chord. Picked one set per break, with a jitter too small to reach a just ratio.
giPaneColMul[] fillarray \
  2.2330, 2.8805, 4.1145,  2.1749, 3.1638, 4.1170,  2.0853, 2.9010, 3.7677, \
  2.2773, 3.1906, 4.1078,  2.3922, 3.0749, 4.2988,  1.9514, 2.7446, 3.7504, \
  2.1097, 2.9241, 4.1149,  2.2413, 3.1170, 4.2879,  2.1635, 2.8152, 3.8885, \
  1.9519, 3.1047, 4.2747,  1.9519, 2.8521, 4.0988,  2.2532, 2.9241, 4.2711

opcode RouteMonoFrac(aDry:a, iPan:i, iDist:i, iWidth:i, iLpMax:i, iLpScale:i, iDest:i):void
  if iDest >= 1 && iDest <= giOutCount then
    gaOut[iDest - 1] = gaOut[iDest - 1] + aDry
  else
    aL, aR FractureSpatialITD aDry, iPan, iDist, iWidth, iLpMax, iLpScale
    gaFL += aL
    gaFR += aR
  endif
endop

opcode RouteStereoFrac(aDryL:a, aDryR:a, iPan:i, iDist:i, iWidth:i, iDest:i):void
  if iDest >= 1 && iDest <= giOutCount then
    gaOut[iDest - 1] = gaOut[iDest - 1] + (aDryL + aDryR) * 0.7071
  else
    iLp  = limit(19000 / (1 + 3.0 * iDist), 1200, 19000)
    aFL  tone aDryL, iLp
    aFR  tone aDryR, iLp
    iG   = 1 / (1 + 2.0 * iDist)
    iP   = limit(iPan, 0.02, 0.98)
    iLg  = sqrt(1 - iP)
    iRg  = sqrt(iP)
    aOutL = aFL * iG * iLg
    aOutR = aFR * iG * iRg
    if iWidth > 0.01 then
      iITD = max(0.00003, abs(iP - 0.5) * iWidth * 0.001)
      aDlL delay aOutL, iITD
      aDlR delay aOutR, iITD
      if iP < 0.5 then
        gaFL += aOutL
        gaFR += aDlR
      else
        gaFL += aDlL
        gaFR += aOutR
      endif
    else
      gaFL += aOutL
      gaFR += aOutR
    endif
  endif
endop

; -----------------------------------------------------------------------------
; instr 1: UI button dispatcher (0=Break, 1=Intact Impact, 2=Impact->Break)
; -----------------------------------------------------------------------------
instr 1
  iMode  = p4
  iMatA  chnget "materialA"
  iPitA  chnget "pitchA"
  iDecA  chnget "decayA"
  iBriA  chnget "brightA"
  iMasA  chnget "massA"
  iHrdA  chnget "hardA"
  iGrnA  chnget "grainA"
  iLvlA  chnget "levelA"

  iMatB  chnget "materialB"
  iPitB  chnget "pitchB"
  iDecB  chnget "decayB"
  iBriB  chnget "brightB"
  iMasB  chnget "massB"
  iHrdB  chnget "hardB"
  iGrnB  chnget "grainB"
  iLvlB  chnget "levelB"

  iForce chnget "force"
  iFrang chnget "frangibility"
  iHgt   chnget "height"

  if iMode == 1 then
    schedule 11, 0, 0.01, \
      iMatA, iPitA, iDecA, iBriA, iMasA, iHrdA, iGrnA, iLvlA, \
      iMatB, iPitB, iDecB, iBriB, iMasB, iHrdB, iGrnB, iLvlB, \
      limit(iForce * 0.65, 0.12, 0.85), 0.12, 0.24, 0.68, 0.68, 0, 0
  elseif iMode == 2 then
    schedule 11, 0.00, 0.01, \
      iMatA, iPitA, iDecA, iBriA, iMasA, iHrdA, iGrnA, iLvlA, \
      iMatB, iPitB, iDecB, iBriB, iMasB, iHrdB, iGrnB, iLvlB, \
      limit(iForce * 0.38, 0.14, 0.60), 0.10, 0.24, 0.65, 0.68, 0, 0
    schedule 11, 0.68, 0.01, \
      iMatA, iPitA, iDecA, iBriA, iMasA, iHrdA, iGrnA, iLvlA, \
      iMatB, iPitB, iDecB, iBriB, iMasB, iHrdB, iGrnB, iLvlB, \
      limit(iForce * 0.70, 0.25, 0.85), 0.12, 0.24, 0.68, 0.68, 0, 0
    schedule 20, 1.40, 0.01, \
      iMatA, iPitA, iDecA, iBriA, iMasA, iHrdA, iGrnA, iLvlA, \
      iMatB, iPitB, iDecB, iBriB, iMasB, iHrdB, iGrnB, iLvlB, \
      iForce, iFrang, iHgt, 0.50, 0, 0
  else
    schedule 20, 0, 0.01, \
      iMatA, iPitA, iDecA, iBriA, iMasA, iHrdA, iGrnA, iLvlA, \
      iMatB, iPitB, iDecB, iBriB, iMasB, iHrdB, iGrnB, iLvlB, \
      iForce, iFrang, iHgt, 0.50, 0, 0
  endif
  turnoff
endin

; -----------------------------------------------------------------------------
; instr 11: Coherent Two-Body Impact (sub-threshold intact hit via ImpactPair)
; -----------------------------------------------------------------------------
instr 11
  iMyGen = (pcount() >= 27 && p27 >= 0 ? int(p27) : giBreakGen)
  if iMyGen != giBreakGen then
    turnoff
    igoto Done11
  endif
  iA:ImpactBody = MakeImpactBody(p4,  p5,  p6,  p7,  p8,  p9,  p10, p11)
  iB:ImpactBody = MakeImpactBody(p12, p13, p14, p15, p16, p17, p18, p19)
  iHit:ImpactEvent init p20, p21, p22, p23, p24, 1.0, 0.0
  iDestA = int(p25)
  iDestB = int(p26)

  p3 = max(0.30, 0.14 + 1.45 * max(iA.iDecay, iB.iDecay))
  aA, aB ImpactPair iA, iB, iHit
  aEnd linseg 1, p3 - 0.015, 1, 0.015, 0
  aRst, kRstStop ResetGate iMyGen

  ; Respect audition listen mode on 2D mix (0=Both, 1=Object only, 2=Surface only).
  ; Seed portk at i-time state so muted bodies never leak their 0..4 ms attack transient.
  iListen0 = round(chnget:i("listen"))
  iObjG0   = (iDestA == 0 && iListen0 == 2 ? 0 : 1)
  iFlrG0   = (iDestB == 0 && iListen0 == 1 ? 0 : 1)
  kListen  chnget "listen"
  kObjG    portk (iDestA == 0 && round(kListen) == 2 ? 0 : 1), 0.004, iObjG0
  kFlrG    portk (iDestB == 0 && round(kListen) == 1 ? 0 : 1), 0.004, iFlrG0

  RouteMonoFrac aA * aEnd * aRst * kObjG, 0.50, 0.12, 0.0, 19000, 2.0, iDestA
  RouteMonoFrac aB * aEnd * aRst * kFlrG, 0.50, 0.12, 0.0, 19000, 2.0, iDestB
  if kRstStop == 1 then
    turnoff
  endif
Done11:
endin

; -----------------------------------------------------------------------------
; instr 20: Coherent Physical Fracture Dispatcher (p4..p25, optional p26..p31)
;   p4..p11  : Breaking object ImpactBody (mat, pitch, decay, bright, mass, hard, grain, level)
;   p12..p19 : Surface ImpactBody   (mat, pitch, decay, bright, mass, hard, grain, level)
;   p20=force (0.1..1), p21=frangibility (0.2..2.5), p22=heightM (0.15..2.5),
;   p23=pan (0.05..0.95), p24=dest (0=2D, 1..8=3D), p25=skipBlow
;   [optional recursion: p26=gen (0..3), p27=curSize, p28=origSize,
;                        p29=ctxSlot, p30=ctxGen, p31=breakResetGen]
; -----------------------------------------------------------------------------
instr 20
  iMyGen = (pcount() >= 31 && p31 >= 0 ? int(p31) : giBreakGen)
  if iMyGen != giBreakGen then
    turnoff
    igoto Done20
  endif

  iMat      = limit(round(p4), 0, 12)
  iBaseF    = limit(p5, 50, 2400)
  iBright   = limit(p7 * 1.15, 0.10, 1.60)
  iMass     = limit(p8, 0.03, 30.0)
  iFloorHrd = limit(p17, 0.05, 1.0)
  iForce    = limit(p20, 0.08, 1.0)
  iFrangIn  = limit(p21, 0.001, 4.0)
  iHeight   = limit(p22, 0.15, 2.50)
  iPanC     = limit(p23, 0.04, 0.96)
  iDest     = int(p24)
  iGen      = (pcount() >= 26 ? int(p26) : 0)

  ; Derive normalized physical size (0.45..1.0) from object mass on Gen 0,
  ; and real impact speed (m/s) from force + drop height.
  iOrigSize = (pcount() >= 28 && p28 > 0.01 ? p28 : limit(0.48 + 0.16 * log(1 + iMass * 2.5), 0.48, 0.96))
  iS        = (pcount() >= 27 && p27 > 0.004 ? p27 : iOrigSize)
  iV        = (iGen == 0 ? (2.4 + 6.8 * iForce) * (0.68 + 0.45 * sqrt(iHeight)) : limit(iForce * 8.0, 0.5, 14.0))

  iM:FractureMaterial = FractureMaterialProfile(iMat)
  iDist     = 0.15
  iGain     = 0.135
  iWidth    = 1.32

  ; Store intact object + surface ImpactBody context once on Gen 0 with a monotonic
  ; generation token (`giFracCtxGen`) so deferred bounces/re-breaks never read
  ; overwritten data from another fracture even under heavy overlap.
  if iGen == 0 || pcount() < 30 || p29 < 0 then
    iCtx, iCtxGen StoreFracCtx p4, p5, p6, p7, p8, p9, p10, p11, p12, p13, p14, p15, p16, p17, p18, p19
  else
    iCtx    = int(p29)
    iCtxGen = int(p30)
  endif

  ; Surface hardness scales bounce restitution (carpet damps shards rapidly).
  iFlBounce = 0.25 + 0.75 * iFloorHrd
  iRest     = limit(iM.iRest * iFlBounce, 0.06, 0.85)
  iEs       = iS * iS * iS * iV * iV
  iFrag     = limit(iM.iFrag * iFrangIn, 0, 4)
  iMode     = iM.iMode
  iBreaks   = (iMode == 1 || iMode == 2 || iMode == 4 ? 0 : (iFrag >= 0.02 ? 1 : 0))

  ; Soft-capped fragment count tailored per material class:
  ; - Wood: 3-6 distinct boards/planks (less crowded, clearer heavy planks).
  ; - Cardboard: 2-3 light damped flaps (main texture is `FractureCardboardTear` sandpaper).
  ; - Large Glass (WindowPane, mass >= 1.8 kg): dense shimmer of tiny shards + 2 extra
  ;   staggered pane collapses scheduled below.
  ; - Stone/Ice: 5-12 chunky blocks + gravel.
  ; - Glass/Ceramic: rich multi-gen shard cascades.
  iNmax     = 2 + 65.0 * iFrag * sqrt(iEs / giGcRef)
  iNr       random 0.65, 1.35
  iN        = max(2, int(28.0 * (1 - exp(-(iNmax * iNr) / 28.0))))
  if iMat == 1 && iGen == 0 then
    iWoodCap = (iMass < 0.40 ? 3 : 6)
    iN = limit(int(2 + 3.0 * iFrag * iForce * random:i(0.85, 1.15)), 2, iWoodCap)
  elseif iMat == 9 && iGen == 0 then
    ; Cardboard tears & folds fibrously (pizza/shipping box) — zero hard bouncing chunks.
    iN = 0
  elseif iMat == 2 && iMass >= 0.35 && iGen == 0 then
    ; A heavier vessel leaves more and larger pieces, and the count follows the mass
    ; instead of stepping at one threshold: a bottle is not a tumbler.
    iGlassW = sqrt(limit(iMass, 0, 4.5) / 4.5)
    if iMass >= 1.2 then
      ; A sheet breaks into as many pieces as the blow can make. Taking the count from
      ; the energy instead of the saturating curve is what makes a hard hit a bigger
      ; break and not only a louder one.
      iN = limit(int(iNmax * random:i(0.85, 1.15)), 8, 40)
    else
      iN = limit(iN + int(2 + 5 * iGlassW), int(8 + 8 * iGlassW), 24)
    endif
  elseif (iMat == 3 || iMat == 8) && iGen == 0 then
    iN = limit(iN, 5, 12)
  elseif iMat == 11 && iGen == 0 then
    iN = limit(iN, 5, 11)
  elseif iGen > 0 then
    iN = min(iN, 7)
  endif

  ; Split strain energy into surface creation (Ef) and fragment kinetic energy (Ek).
  iNdiv     = max(iN, 1)
  iEf       = min(0.80 * iEs, iM.iGc * 1.1e-5 * iS * iS * (iNdiv ^ 0.60))
  iEf       = (iMode == 3 ? 0.48 * iEs : iEf)
  iEk       = max(iEs - iEf, 0)
  ; Calibrate shard/dust gain relative to Material Impacts `ImpactPair` level.
  ; Ceramic trimmed down slightly (`1.70`) so tiny ascending chips don't dominate potsherds.
  iMatGain  = (iMat == 2 ? 3.10 : (iMat == 6 ? 1.70 : (iMat == 11 ? 1.35 : 1.0)))
  iAmpK     = sqrt(iEk / iNdiv) * 2.6 * iGain * iMatGain

  ; 0. Coherent Material Impacts initial blow at t=0 (Gen 0 only, skipped if 3D
  ;    ImpactSurface already synthesized the exact collision blow).
  ;    For shattering Glass, truncate intact low cavity (<=32 ms) so open shards lead;
  ;    for Cardboard, keep blow soft & dry so the pizza-box crush & paper tear dominate.
  if iGen == 0 && p25 < 0.5 then
    iBlowDec = (iMat == 2 ? min(p6, 0.032) : (iMat == 9 ? min(p6, 0.025) : (iMat == 1 ? min(p6, 0.055) : (iMode == 1 ? min(p6, 0.22) : min(p6, 0.065 + 0.12 * p6)))))
    iBlowFrc = (iMat == 9 ? 0.18 : (iMat == 1 ? 0.72 : 0.92))
    schedule 11, 0, 0.01, \
      p4,  p5,  iBlowDec, p7,  p8,  p9,  p10, p11, \
      p12, p13, p14, p15, p16, p17, p18, p19, \
      limit(iForce * iBlowFrc, 0.15, 1.0), 0.12, 0.24, 0.65, 0.65, iDest, iDest, iMyGen
  endif

  ; Precompute parameterized Wood Skreeek duration & expressiveness on Gen 0 so BOTH
  ; `instr 27` (skreeek + crick cascade) AND detached landing planks (`instr 22`) share
  ; exact physical timing (planks hit the surface right as the skreeek snaps apart).
  ; Optional real-time channels default cleanly to 1.0 when unset (`<= 0.001`):
  ;   woodCreak    : skreeek loudness/intensity (0.2..2.4)
  ;   woodNoise    : fibrous tearing noisiness & brightness (0.1..2.2)
  ;   woodLen      : skreeek length multiplier (0.3..2.4, short snap <-> long rip)
  ;   woodCricks   : crick/splinter count & stick-slip density (0.2..2.5)
  ;   woodCrickVol : discrete crick loudness (0.15..2.0, quiet numerous cricks <-> loud KRAKs)
  iWoodSplitDur = 0.20
  if iMat == 1 && iGen == 0 then
    iWCreakCh  = (chnget:i("woodCreak")    > 0.001 ? limit(chnget:i("woodCreak"),    0.20, 2.40) : 1.0)
    iWNoiseCh  = (chnget:i("woodNoise")    > 0.001 ? limit(chnget:i("woodNoise"),    0.10, 2.20) : 1.0)
    iWLenCh    = (chnget:i("woodLen")      > 0.001 ? limit(chnget:i("woodLen"),      0.30, 2.40) : 1.0)
    iWCricksCh = (chnget:i("woodCricks")   > 0.001 ? limit(chnget:i("woodCricks"),   0.20, 2.50) : 1.0)
    iWCrkVolCh = (chnget:i("woodCrickVol") > 0.001 ? limit(chnget:i("woodCrickVol"), 0.15, 2.00) : 1.0)

    iWHard        = limit(p9,  0.20, 1.00)
    iWGrain       = limit(p10, 0.05, 1.00)
    iWSizeDur     = limit(((210.0 / max(iBaseF, 55.0)) ^ 0.45) * (0.76 + 0.10 * log(1 + iMass * 2.0)), 0.45, 1.55)
    iWoodSplitDur = limit((0.080 + 0.045 * sqrt(iEs / 16.0)) * iWSizeDur * (0.85 + 0.18 * iFrangIn) * iWLenCh * random:i(0.88, 1.14), 0.048, 0.48)
    iWCreakInt    = limit((0.92 + 0.35 * iWGrain) * (0.88 + 0.20 * iFrangIn) * iWCreakCh, 0.25, 2.40)
    iWCreakNoise  = limit((0.55 + 1.10 * iWGrain) * iWNoiseCh, 0.08, 2.20)
    iWCreakDen    = limit((0.68 + 0.95 * iWGrain) * (0.80 + 0.25 * iFrangIn) * iWCricksCh, 0.25, 2.50)
    iWCreakBri    = limit(iBright * (0.55 + 0.50 * iWNoiseCh), 0.12, 1.75)
    iWCrackVol    = limit((0.72 + 0.45 * iWHard) * iWCrkVolCh, 0.15, 2.00)
  endif

  ; Respect 2D audition listen mode (0=Both, 1=Object only, 2=Surface only).
  iMuteObj = (iDest == 0 && round(chnget:i("listen")) == 2 ? 1 : 0)

  ; Large Glass Window Pane (mass >= 1.8 kg, Gen 0): schedule 2 clearly separated
  ; secondary pane collapses (`~0.42 s` & `~0.95 s`, opposite sides of the stereo field)
  ; with their own impact crash onset (`p25 = 0`) and weighty glass-sheet pitch (`440/520 Hz`)
  ; so the listener hears 3 distinct collapses of large pane pieces + tiny shards.
  if iMat == 2 && iMass >= 1.8 && iGen == 0 && iBreaks == 1 then
    ; How many pieces let go, and how fast they follow one another, are drawn per break:
    ; one pane clatters down at once, the next keeps dropping for a couple of seconds.
    ; Each collapse carries less mass than the threshold above, so it cannot spawn more.
    iPanSide = (random:i(0, 1) < 0.5 ? -1 : 1)
    ; How much of the sheet follows the first piece down depends on the blow.
    iColBias = limit((iForce - 0.30) * 1.45, 0, 1)
    iColN    = (random:i(0, 1) < 0.34 - 0.26 * iColBias ? 1 \
                : (random:i(0, 1) < 0.55 - 0.20 * iColBias ? 2 : 3))
    iColSet  = int(limit(random:i(0, 12), 0, 11.999))
    iPace    random 0.10, 1.00
    iStep    = 0.085 + 1.55 * (iPace * iPace)
    ; The pieces can come down gathering speed or dragging their feet, drawn per break.
    iDrift   random 0.62, 1.70
    ; The first piece follows the break closely whatever the pace that comes after it.
    iColDly  = (0.13 + 0.58 * (iPace * iPace)) * random:i(0.80, 1.25)
    iCol     = 0
    while iCol < iColN do
      iColF    = iBaseF * giPaneColMul[iColSet * 3 + iCol] * random:i(0.993, 1.007)
      iColMass = (iCol == 0 ? 1.10 : (iCol == 1 ? 0.85 : 0.66)) * random:i(0.90, 1.10)
      iColFrc  = (iCol == 0 ? 0.94 : (iCol == 1 ? 0.84 : 0.74)) * random:i(0.92, 1.06)
      iColHgt  = (iCol == 0 ? 0.88 : (iCol == 1 ? 0.78 : 0.70))
      iColSize = (iCol == 0 ? 0.88 : (iCol == 1 ? 0.76 : 0.66))
      iColSide = (iCol % 2 == 0 ? iPanSide : -iPanSide) * random:i(0.85, 1.15)
      schedule 20, iColDly, 0.01, \
        2, iColF, 0.075, max(p7, 0.90), iColMass, p9, p10, p11, \
        p12, p13, p14, p15, p16, p17, p18, p19, \
        limit(iForce * iColFrc, 0.24, 0.98), \
        limit(iFrangIn * 1.15 * random:i(0.95, 1.20), 0.4, 3.0), iHeight * iColHgt, \
        limit(iPanC + iColSide * 0.29, 0.08, 0.92), iDest, 0, \
        0, iS * iColSize, iOrigSize, iCtx, iCtxGen, iMyGen
      iColDly += iStep * (iDrift ^ (iCol + 1)) * random:i(0.70, 1.40)
      iCol += 1
    od
  endif

  ; 1. Rayleigh-wave onset fracture click (when shattering).
  if iBreaks == 1 && iMuteObj == 0 then
    iAe = sqrt(iEf) * 0.90
    schedule 21, 0, 0.03, (iMat == 2 ? max(iBaseF * 2.2, 620) : iBaseF), iS, iM.iStiff, iAe, iPanC, iDest, 0, iMyGen
  endif

  ; 2. Explosive stereo Poisson dust cloud above shattering transition (iMu > 1).
  ;    Ice uses its own `crunch` layer; Wood & Cardboard use dry fibrous tears (no glassy dust hiss).
  iMu = iEs / (max(iM.iGc, 1.0) * 2.0e-3)
  if iBreaks == 1 && iGen == 0 && iMu > 1 && iM.iDust > 0.5 && iMat != 11 && iMat != 1 && iMat != 9 && iMuteObj == 0 then
    iDen       = limit(300 * iM.iDust * (iMu ^ 0.30), 400, 26000)
    iDustBoost = (iMat == 2 ? (iMass >= 0.75 ? 1.95 : 1.55) : (iMat == 6 ? 1.25 : 1.0))
    iAmpD      = limit(sqrt(iEk / iNdiv) * 6.0 * (iM.iDust / 14.0) * min(1, (iMu - 1) ^ 0.45) * iDustBoost, 0, 14)
    iFcD       = (iMat == 2 ? limit((iMass >= 0.75 ? 6400 : max(iBaseF, 900) * iM.iStiff * 5.8), 3400, min(9800, sr * 0.38)) \
                            : limit(iBaseF * iM.iStiff * 9.0, 900, sr * 0.38))
    schedule 23, 0, 0.42, iDen, iFcD, iAmpD * iGain, iPanC, iDest
    if iMat == 2 && iMass < 1.2 then
      ; The pieces keep landing and sliding long after a vessel lets go, and how
      ; many there are follows the mass: a bottle rains where a tumbler ticks.
      iRainW   = sqrt(limit(iMass, 0.05, 4.5) / 4.5)
      iRainDen = limit(55 + 420 * iRainW * (0.55 + 0.45 * iFrangIn), 55, 480)
      iRainDur = limit(0.45 + 2.1 * iRainW * random:i(0.80, 1.30), 0.45, 3.2)
      ; Small debris is small whatever it came from, so the rain sits in its own
      ; bright register while the big pieces carry the body's pitch.
      iRainF   = limit(max(iBaseF * 3.2, 2600) * random:i(0.90, 1.12), 2200, 5600)
      iRainAmp = limit(iAmpD * 2.20 * (0.55 + 0.45 * iRainW), 0, 34)
      schedule 29, random:i(0.010, 0.045), iRainDur, \
        iRainDen, iRainF, iRainAmp * iGain, iRainDur, 2.1, iPanC, iDest
    endif
  endif

  ; 3. Material-specific primary fracture layers on Gen 0.
  if iMuteObj == 0 then
    if iMode == 3 && iBreaks == 1 && iGen == 0 then
      ; Rigid plastic: 1-3 crisp whip snaps
      schedule 26, 0, 0.01, iMat, iBaseF, iS, iV, iPanC, iDist, iGain, iDest
    endif
    if iMat == 1 && iBreaks == 1 && iGen == 0 then
      ; Wood ONLY: expressive parameterized fibrous skreeek + crick cascade.
      ; Use stiffness=1.0 for the fibre layer so WoodCrack fibre snaps stay crisp (1.5-5.2 kHz).
      schedule 27, 0, 0.01, iBaseF, iS, iV, iPanC, iDist, iGain, 1.0, iDest, \
        iWCreakBri, iWoodSplitDur, iWCreakInt, iWCreakNoise, iWCreakDen, iWHard, iWCrackVol, iMyGen
    endif
    if iMat == 9 && iBreaks == 1 && iGen == 0 then
      ; Cardboard: hollow corrugated box crush + Csound 7 native `sandpaper` kraft tear
      schedule 28, 0, 0.38, iBaseF, iS, iV, iPanC, iDist, iGain, iBright, iDest, 4, iMyGen
    endif
    if (iMat == 3 || iMat == 8) && iBreaks == 1 && iGen == 0 then
      ; Stone / Granular: deep rock shockwave + mineral crunch
      schedule 28, 0, 0.18, iBaseF, iS, iV, iPanC, iDist, iGain, iM.iStiff, iDest, 0, iMyGen
    endif
    if iMat == 11 && iBreaks == 1 && iGen == 0 then
      ; Ice: size-aware crystalline cleavage + Csound 7 native `crunch` PhISM
      schedule 28, 0, 0.56, iBaseF, iS, iV, iPanC, iDist, iGain, iBright, iDest, 3, iMyGen
    endif
  endif

  ; 4. Non-shattering & dual-mode failure regimes:
  ;    - Metal (iMode==1): Frangibility controls the continuum cleanly.
  ;        * Low Frangibility (<0.75): ductile sheet buckling/bending (`FractureMetalPlate`)
  ;        * Medium/High Frangibility (>=0.75): structural break blending a tighter
  ;          plate crash with 3-7 flying/bouncing metal pieces (`MetalImpact x Surface`).
  ;    - Leather/Fabric (iMode==2): sparse accelerating fibrous tear
  ;    - Rubber/Water (iMode==4): elastic/fluid rupture burst
  if iBreaks == 0 then
    if iMode == 1 then
      iPlateGain = (iFrangIn < 0.75 ? 0.80 : limit(0.78 - 0.10 * (iFrangIn - 0.75), 0.62, 0.78))
      iPlateTail = (iFrangIn < 0.75 ? 1.00 : limit(0.98 - 0.14 * (iFrangIn - 0.75), 0.72, 0.98))
      if iMuteObj == 0 then
        schedule 24, 0, 0.01, iBaseF, iS, iV, iBright, iPanC, iDist, iGain * iPlateGain, iDest, iPlateTail
      endif
      if iFrangIn >= 0.75 then
        ; Structural metal failure: spawn 3-7 metal chunks/bolts that land staggered after
        ; the break and bounce with realistic accelerating gravity decay ("clank..clink.tk-tk-tkr").
        iMetalN = limit(int(3 + 1.6 * (iFrangIn - 0.50) * (0.45 + 0.55 * iForce)), 3, 5)
        iCk = 0
        while iCk < iMetalN do
          iFracM = (iCk < 2 ? random:i(0.32, 0.56) : random:i(0.11, 0.30))
          iCsM   = max(iS * iFracM, 0.02)
          iCvM   = iV * iRest * random:i(0.35, 0.88) * ((iCsM / iS) ^ -0.22)
          iFlM   = limit((0.19 + 0.24 * sqrt(iHeight)) * random:i(0.80, 1.30), 0.15, 0.68)
          iDlyM  = (iCk < 2 ? random:i(0.140, 0.340) : random:i(0.300, 0.850))
          schedule 22, iDlyM, 0.01, \
            0, iBaseF, iCsM, iOrigSize, iGain * 1.45 * (0.45 + 0.55 * iForce), iBright, \
            limit(iPanC + random:i(-0.34, 0.34), 0.05, 0.95), iDist * random:i(0.88, 1.32), 1, \
            iCvM, iFlM, 0, 0.001, iFloorHrd, iDest, iCtx, iCtxGen, iMyGen
          iCk += 1
        od
      elseif iForce >= 0.72 then
        ; Even on heavy ductile bends, 1 loose rivet/washer can pop off and skitter.
        iCsM = iS * random:i(0.12, 0.22)
        iCvM = iV * iRest * random:i(0.35, 0.75)
        iFlM = limit((0.10 + 0.12 * sqrt(iHeight)) * random:i(0.75, 1.30), 0.08, 0.36)
        schedule 22, random:i(0.10, 0.24), 0.01, \
          0, iBaseF, iCsM, iOrigSize, iGain * 1.05 * iForce, iBright, \
          limit(iPanC + random:i(-0.28, 0.28), 0.06, 0.94), iDist * 1.1, 1, \
          iCvM, iFlM, 0, 0.001, iFloorHrd, iDest, iCtx, iCtxGen, iMyGen
      endif
    elseif iMode == 2 then
      if iMuteObj == 0 then
        schedule 25, 0, 0.01, iMat, iBaseF, iS, iV, iPanC, iDist, iGain * 1.85, iDest, iMyGen, p7
      endif
    else
      ; Rubber / Water: elastic burst layered onto the coherent blow above.
      if iMuteObj == 0 then
        schedule 21, 0, 0.12, iBaseF, iS, iMat, sqrt(iEs) * 0.65 * iGain, iPanC, iDest, 1, iMyGen
      endif
    endif
  else
    ; 5. Spawn N fragments from the calibrated power-law size distribution.
    ; The blow, as -1 for a nudge and +1 for everything the material can take.
    iBlowN    = limit((iForce - 0.60) / 0.40, -1, 1)
    iGlChunks = int(3.2 - 1.2 * max(iBlowN, 0))
    iGlSpl    = int(6 + 4.4 * max(iBlowN, 0))
    iTau  = 1.17
    iP    = 1 - iTau
    if iMat == 1 || iMat == 9 then
      ; Wood & Cardboard break into medium-large planks/flaps, never tiny 3 kHz gravel.
      iSmin = 0.30
      iSmax = 0.82
    elseif iMat == 3 || iMat == 8 then
      iSmin = 0.18
      iSmax = 0.84
    elseif iMat == 11 then
      iSmin = (iMass < 0.6 ? 0.14 : 0.22)
      iSmax = (iMass < 0.6 ? 0.65 : 0.78)
    elseif iMat == 2 then
      ; Large window panes mix hefty glass pane triangles (0.54..0.86) with abundant fine shards.
      if iMass >= 1.2 then
        ; A harder blow makes more new surface, so it leaves smaller pieces: the law
        ; steepens and its floor drops with the blow.
        iTau  = 1.17 + 0.22 * iBlowN
        iP    = 1 - iTau
        iSmin = limit(0.080 * (1 - 0.55 * iBlowN), 0.030, 0.140)
        iSmax = limit(0.860 - 0.10 * iBlowN, 0.70, 0.90)
      else
        iSmin = (iMass >= 0.75 ? 0.080 : 0.085)
        iSmax = (iMass >= 0.75 ? 0.860 : 0.720)
      endif
    elseif iMat == 6 then
      ; Ceramic: avoid overly tiny ascending high-pitched slivers.
      iSmin = limit(max(0.11, iBaseF * iOrigSize / (4400.0 * max(iS, 0.004))), 0.11, 0.58)
      iSmax = 0.80
    else
      iSmin = limit(0.06 / max(iFrag, 0.05), 0.06, 0.50)
      iSmin = limit(max(iSmin, iBaseF * iOrigSize / (5200.0 * max(iS, 0.004))), 0.06, 0.60)
      iSmax = 0.80
    endif

    iI = 0
    while iI < iN do
      iU random 0.0001, 0.9999
      if (iMat == 1 || iMat == 9) && iGen == 0 && iI < 2 then
        ; Guarantee 2 distinct heavy wooden planks tumbling after the initial crack.
        iFrac random 0.52, 0.82
      elseif iMat == 2 && iMass >= 0.75 && iGen == 0 && iI < iGlChunks then
        ; Guarantee large glass pane chunks alongside the fine window shards. A hard
        ; blow leaves fewer of them whole, and more splinters in their place.
        iFrac random 0.54, 0.86
      elseif iMat == 2 && iMass >= 0.75 && iGen == 0 && iI < iGlChunks + iGlSpl then
        ; Tiny sparkling high-pitched glass splinters, one group per collapse.
        iFrac random 0.038, 0.095
      elseif (iMat == 3 || iMat == 8) && iGen == 0 && iI < 3 then
        ; Guarantee >=3 heavy low-pitched stone chunks alongside smaller gravel.
        iFrac random 0.48, 0.84
      elseif iMat == 11 && iGen == 0 && iI < 3 then
        ; Guarantee >=3 heavy cold ice chunks alongside smaller chips.
        iFrac random 0.42, 0.76
      else
        iFrac = (iSmin ^ iP + iU * (iSmax ^ iP - iSmin ^ iP)) ^ (1 / iP)
      endif
      iCs = max(iS * iFrac, 0.004)
      ; Conservation of momentum: smaller pieces launch faster -> fly higher & land later.
      ; For Wood/Cardboard planks on Gen 0, preserve real initial drop speed onto the surface
      ; (do not pre-multiply by restitution before the plank has even landed).
      if (iMat == 1 || iMat == 9) && iGen == 0 then
        iCv = iV * (iI < 2 ? random:i(0.68, 0.96) : random:i(0.45, 0.80))
      else
        iCv = iV * iRest * random:i(0.25, 1.00) * ((iCs / iS) ^ -0.30)
      endif
      iSp = random:i(-0.34, 0.34)
      iDd = random:i(0.85, 1.35)

      if iMat == 4 then
        iFly = limit(0.095 + 2 * iCv * random:i(0.35, 1.05) / 9.81, 0.095, 0.85)
        iDly random 0.055, 0.145
      elseif iMat == 1 && iGen == 0 then
        ; Place separated wooden halves/planks cleanly AFTER the skreeek + separation KRAK
        ; so the skreeek reads crisp and uncrowded, followed by clear falling & bouncing planks.
        iFly = (iI < 2 ? random:i(0.080, 0.160) : random:i(0.100, 0.220))
        iDly = (iI < 2 ? (iWoodSplitDur + random:i(0.065, 0.165)) \
                       : (iWoodSplitDur + random:i(0.165, 0.340)))
      elseif iMat == 9 && iGen == 0 then
        iFly = random:i(0.075, 0.165)
        iDly = random:i(0.145, 0.320)
      elseif iMat == 11 && iGen == 0 then
        iFly = limit(0.045 + 2 * iCv * random:i(0.18, 0.65) / 9.81, 0.045, 0.78)
        iDly random 0.035, 0.190
      else
        ; Keep t=0 blow/crack synchronous while spreading debris spawns across ~8-50 ms
        ; so 8 simultaneous stone/glass breaks never pile all modal inits into block 0.
        iFly = limit(2 * iCv * random:i(0.10, 0.75) / 9.81, 0.012, 1.20)
        iDly = 0.006 + (iI / max(iN, 1)) * 0.036 + random:i(0.001, 0.012)
        if iMat == 2 && iMass < 1.2 then
          ; A vessel comes apart as the crack front travels its wall, not all at once,
          ; so the pieces are spawned across that window instead of landing together.
          iDly = 0.003 + ((iI / max(iN, 1)) ^ 1.6) * (0.06 + 0.20 * min(iS, 1.0)) \
                 * random:i(0.55, 1.45) + random:i(0.001, 0.016)
        endif
      endif

      iSizeExp  = (iMat == 3 || iMat == 8 ? 0.12 : 0.35)
      iPieceAmp = iAmpK * ((iCs / iS) ^ iSizeExp) * (iMat == 4 ? 1.35 : 1.0)
      schedule 22, iDly, 0.01, \
        iMat, iBaseF, iCs, iOrigSize, iPieceAmp, iBright, \
        limit(iPanC + iSp, 0.03, 0.97), iDist * iDd, iGen + 1, \
        iCv, iFly, 0, iFrangIn, iFloorHrd, iDest, iCtx, iCtxGen, iMyGen
      iI += 1
    od
  endif
Done20:
  turnoff
endin

; -----------------------------------------------------------------------------
; instr 21: Rayleigh Onset Click (or Elastic Burst when p10 >= 0.5)
; -----------------------------------------------------------------------------
instr 21
  iMyGen = (pcount() >= 11 && p11 >= 0 ? int(p11) : giBreakGen)
  if iMyGen != giBreakGen then
    turnoff
    igoto Done21
  endif
  iIsBurst = (pcount() >= 10 ? p10 : 0)
  aRst, kRstStop ResetGate iMyGen
  if iIsBurst >= 0.5 then
    p3 = 0.12
    aSig FractureElasticBurst p6, p4, p7, 0.65
    RouteMonoFrac aSig * aRst, p8, 0.15, 1.1, 19000, 2.5, int(p9)
  else
    p3 = 0.025
    aCrk FractureRayleighClick p4, p5, p6, p7
    RouteMonoFrac aCrk * aRst, p8, 0.15, 0.0, 19000, 2.0, int(p9)
  endif
  if kRstStop == 1 then
    turnoff
  endif
Done21:
endin

; -----------------------------------------------------------------------------
; instr 22: Material-Coherent Recursive Fragment Voice (Bounce + 4-Gen Re-Break)
; Uses generation-checked `CheckFracCtx(iCtx, iCtxGen)` so deferred voices
; NEVER read overwritten data from another fracture even under >64 overlaps.
; p4=mat, p5=baseF, p6=size, p7=origSize, p8=amp, p9=bright, p10=pan, p11=dist,
; p12=gen, p13=vel, p14=fly, p15=bounceNum, p16=frangIn, p17=floorHard, p18=dest,
; p19=fracCtxSlot, p20=fracCtxGen, p21=breakResetGen
; -----------------------------------------------------------------------------
instr 22
  iMyGen = (pcount() >= 21 && p21 >= 0 ? int(p21) : giBreakGen)
  if iMyGen != giBreakGen then
    turnoff
    igoto Done22
  endif

  iMat      = int(p4)
  iBaseF    = p5
  iS        = p6
  iOrigSize = p7
  iAmp      = p8
  iBright   = p9
  iPan      = limit(p10, 0.02, 0.98)
  iDist     = limit(p11, 0.05, 1.0)
  iGen      = int(p12)
  iV        = p13
  iFly      = p14
  iNb       = int(p15)
  iFrangIn  = p16
  iFloorHrd = limit(p17, 0.05, 1.0)
  iDest     = int(p18)
  iCtx      = (pcount() >= 19 ? int(p19) : -1)
  iCtxGen   = (pcount() >= 20 ? int(p20) : 0)
  iCtxValid = CheckFracCtx(iCtx, iCtxGen)

  iSizeFrac = limit(iS / max(iOrigSize, 0.01), 0.06, 1.0)
  ; Route real fragments through Material Impacts (`FracturePieceImpact`) only while
  ; `CheckFracCtx` validates the generation AND active voices stay below the real-time
  ; budget guard (`active:i(22) < 10`). Past it, brittle materials fall back onto the
  ; light `FractureShard` voice, and metal goes silent instead: that voice is a
  ; different synthesis, and among clanks a shard reads as a chime.
  iWantImpact = 0
  if iCtxValid == 1 && active:i(22) < 10 then
    if iMat == 0 then
      iWantImpact = (iNb <= 7 ? 1 : 0)
    elseif iMat == 1 || iMat == 9 || iMat == 4 || iMat == 11 then
      iWantImpact = (iNb <= 4 ? 1 : 0)
    elseif iMat == 3 || iMat == 8 then
      iWantImpact = (iSizeFrac >= 0.30 && iGen == 1 && iNb <= 3 ? 1 : 0)
    elseif iMat == 2 || iMat == 6 then
      iWantImpact = (iSizeFrac >= 0.38 && iGen == 1 && iNb <= 2 ? 1 : 0)
    endif
  endif
  iSilent = (iMat == 0 && iWantImpact == 0 ? 1 : 0)

  iListen0 = round(chnget:i("listen"))
  iObjG0   = (iDest == 0 && iListen0 == 2 ? 0 : 1)
  iFlrG0   = (iDest == 0 && iListen0 == 1 ? 0 : 1)
  kListen  chnget "listen"
  kObjG    portk (iDest == 0 && round(kListen) == 2 ? 0 : 1), 0.004, iObjG0
  kFlrG    portk (iDest == 0 && round(kListen) == 1 ? 0 : 1), 0.004, iFlrG0
  aRst, kRstStop ResetGate iMyGen

  if iWantImpact == 1 then
    iOrig:ImpactBody, iFlr:ImpactBody LoadFracCtx iCtx
    iHitForce = limit((iV / 8.5) * (0.45 + 0.55 * (iSizeFrac ^ 0.40)), 0.08, 0.96)
    if iMat == 1 && iNb == 0 then
      ; Ensure separated wooden pieces/planks always land with clean, authoritative body.
      iHitForce = limit(max(iHitForce, 0.42), 0.42, 0.78)
    endif
    aPiece, aFlr, iDur FracturePieceImpact iMat, iOrig, iFlr, iHitForce, iSizeFrac, iNb
    iPieceTrim = (iMat == 0 ? 1.60 : (iMat == 1 ? 1.12 : (iMat == 9 ? 1.05 : (iMat == 3 || iMat == 8 ? 1.35 : (iMat == 11 ? 1.30 : 1.05)))))
    iBncDecay  = (iMat == 1 ? (0.84 ^ iNb) : (0.74 ^ iNb))
    aDry = (aPiece * kObjG + aFlr * kFlrG) * iPieceTrim * iBncDecay
  elseif iSilent == 1 then
    aDry  = 0
    iDur  = 0.02
  else
    aShard, iDur FractureShard iMat, iBaseF, iS, iOrigSize, iAmp, iBright, iGen, iNb, iFloorHrd
    aDry = aShard * kObjG
  endif

  p3 = iDur
  RouteMonoFrac aDry * aRst, iPan, iDist, 1.32, 19000, 3.0, iDest
  if kRstStop == 1 then
    turnoff
  endif

  ; Landing recursion: re-break if s * v^2 exceeds material toughness Gc, else bounce.
  iM:FractureMaterial = FractureMaterialProfile(iMat)
  iRest = limit(iM.iRest * (0.25 + 0.75 * iFloorHrd), 0.06, 0.85)
  iVn   = iV * iRest
  iMaxB = (iMat == 9 ? 2 : (iMat == 1 ? 5 : (iMat == 11 ? 5 : (iMat == 0 ? 7 : (iMat == 3 || iMat == 8 ? 6 : 11)))))
  if iSilent == 0 && iNb < iMaxB && iVn > 0.12 && iAmp > 1.8e-3 then
    ; Only brittle crystalline/stone materials recursively shatter on subsequent bounces.
    iCanBrk = (iM.iFrag * iFrangIn >= 0.02 && iFloorHrd > 0.42 && iGen < 4 && (iMat == 2 || iMat == 6 || iMat == 3) ? 1 : 0)
    if iCanBrk == 1 && (iS * iVn * iVn) > (iM.iGc * 3.0e-3) then
      if iCtxValid == 1 then
        schedule 20, iFly, 0.01, \
          LoadFracCtxRaw(iCtx, 0),  LoadFracCtxRaw(iCtx, 1),  LoadFracCtxRaw(iCtx, 2),  LoadFracCtxRaw(iCtx, 3), \
          LoadFracCtxRaw(iCtx, 4),  LoadFracCtxRaw(iCtx, 5),  LoadFracCtxRaw(iCtx, 6),  LoadFracCtxRaw(iCtx, 7), \
          LoadFracCtxRaw(iCtx, 8),  LoadFracCtxRaw(iCtx, 9),  LoadFracCtxRaw(iCtx, 10), LoadFracCtxRaw(iCtx, 11), \
          LoadFracCtxRaw(iCtx, 12), LoadFracCtxRaw(iCtx, 13), LoadFracCtxRaw(iCtx, 14), LoadFracCtxRaw(iCtx, 15), \
          limit(iVn / 8.0, 0.10, 1.0), iFrangIn, 0.6, iPan, iDest, 1, \
          iGen, iS, iOrigSize, iCtx, iCtxGen, iMyGen
      else
        schedule 20, iFly, 0.01, \
          iMat, iBaseF, 0.3, iBright / 1.15, 0.5, 0.9, 0.1, 1.0, \
          3, 165, 0.09, 0.6, 20.0, iFloorHrd, 0.5, 1.0, \
          limit(iVn / 8.0, 0.10, 1.0), iFrangIn, 0.6, iPan, iDest, 1, \
          iGen, iS, iOrigSize, -1, 0, iMyGen
      endif
    else
      if iMat == 0 then
        ; Gravity-driven accelerating bounce cadence for metal pieces settling on surface.
        iFly2 = limit(iFly * max(iRest, 0.58) * random:i(0.88, 1.02), 0.075, 0.70)
      elseif iMat == 1 || iMat == 9 then
        ; Wooden planks settle in crisp accelerating clacks ("CLAK-KLOK..tok-tk").
        iFly2 = limit(iFly * random:i(0.54, 0.78), 0.024, 0.34)
      else
        iVup2 = (iMat == 4 ? random:i(0.22, 0.78) : random:i(0.12, 0.68))
        iFly2 = limit(2 * iVn * iVup2 / 9.81, 0.012, 0.85)
      endif
      iPan2 = limit(iPan + random:i(-0.07, 0.07), 0.03, 0.97)
      iDst2 = limit(iDist * random:i(1.0, 1.25), 0.05, 1.0)
      schedule 22, iFly, 0.01, \
        iMat, iBaseF, iS, iOrigSize, iAmp * iRest * 0.92, iBright, \
        iPan2, iDst2, iGen, iVn, iFly2, iNb + 1, iFrangIn, iFloorHrd, iDest, iCtx, iCtxGen, iMyGen
    endif
  endif
Done22:
endin

; -----------------------------------------------------------------------------
; instr 23: Stereo Micro-Grain Dust Cloud
; -----------------------------------------------------------------------------
instr 23
  iMyGen = giBreakGen
  iDen  = p4
  iFc   = p5
  iAmp  = p6
  iPan  = limit(p7, 0.02, 0.98)
  iDest = int(p8)
  aRst, kRstStop ResetGate iMyGen
  aL, aR FractureDustCloud iDen, iFc, iAmp, p3
  aL = aL * aRst
  aR = aR * aRst
  if iDest >= 1 && iDest <= giOutCount then
    gaOut[iDest - 1] = gaOut[iDest - 1] + (aL + aR) * 0.7071
  else
    gaFL += aL * sqrt(1 - iPan)
    gaFR += aR * sqrt(iPan)
    gaM1 += aL * 0.45
    gaM2 += aR * 0.45
  endif
  if kRstStop == 1 then
    turnoff
  endif
endin

; -----------------------------------------------------------------------------
; instr 29: Glass Debris Rain (p4=density p5=f0 p6=amp p7=dur p8=spread
;                              p9=pan p10=dest)
; -----------------------------------------------------------------------------
instr 29
  iMyGen  = giBreakGen
  iDen    = p4
  iF0     = p5
  iAmp    = p6
  iDurR   = p7
  iSpread = p8
  iPan    = limit(p9, 0.02, 0.98)
  iDest   = int(p10)
  p3 = iDurR
  aRst, kRstStop ResetGate iMyGen
  aL, aR FractureGlassRain iDen, iF0, iAmp, iDurR, iSpread
  aL = aL * aRst
  aR = aR * aRst
  if iDest >= 1 && iDest <= giOutCount then
    gaOut[iDest - 1] = gaOut[iDest - 1] + (aL + aR) * 0.7071
  else
    gaFL += aL * sqrt(1 - iPan)
    gaFR += aR * sqrt(iPan)
    gaM1 += aL * 0.45
    gaM2 += aR * 0.45
  endif
  if kRstStop == 1 then
    turnoff
  endif
endin

; -----------------------------------------------------------------------------
; instr 24: Ductile Metal Bending Plate (paired MetalImpact responses)
; -----------------------------------------------------------------------------
instr 24
  iMyGen     = giBreakGen
  iBaseF     = p4 * random:i(0.85, 1.18)
  iS         = p5
  iV         = p6
  iBright    = p7
  iPan       = limit(p8, 0.03, 0.97)
  iDist      = limit(p9, 0.05, 1.0)
  iGain      = p10
  iDest      = int(p11)
  iTailScale = (pcount() >= 12 ? limit(p12, 0.25, 1.25) : 1.0)

  iEs      = iS * iS * iS * iV * iV
  iTailU   random 0, 1
  iTailVar = 0.088 * (10.5 ^ (iTailU ^ 1.35)) * iTailScale
  iFoldDur = limit((0.19 + 0.22 * sqrt(iEs / 20.0)) * (0.76 + 0.48 * iTailU) * random:i(0.86, 1.16) * iTailScale, 0.14, 0.62)
  iAmpSh   = sqrt(iEs) * iGain

  aRst, kRstStop ResetGate iMyGen
  aDryL, aDryR, iDur FractureMetalPlate iBaseF, iAmpSh, iBright, iFoldDur, iGain, iTailVar, \
                                        1.4, 3.2, 0.85, 0.36, 1.0, 1.0, 0.85
  p3 = iDur
  RouteStereoFrac aDryL * aRst, aDryR * aRst, iPan, iDist, 1.32, iDest
  if kRstStop == 1 then
    turnoff
  endif
endin

; -----------------------------------------------------------------------------
; instr 25: Sparse Fibrous Tear (Leather & Fabric)
; -----------------------------------------------------------------------------
instr 25
  iMyGen = (pcount() >= 12 && p12 >= 0 ? int(p12) : giBreakGen)
  if iMyGen != giBreakGen then
    turnoff
    igoto Done25
  endif
  iMat    = int(p4)
  iBaseF  = p5
  iS      = p6
  iV      = p7
  iPan    = limit(p8, 0.03, 0.97)
  iDist   = limit(p9, 0.05, 1.0)
  iGain   = p10
  iDest   = int(p11)
  iRawBri = (pcount() >= 13 ? limit(p13, 0.10, 1.0) : 0.45)

  iM:FractureMaterial = FractureMaterialProfile(iMat)
  iGy      = max(iM.iGy, 1.0)
  iEs      = iS * iS * iS * iV * iV
  iHasTear = (iEs >= iGy * 0.45 ? 1 : 0)
  ; For Fabric (iMat==10), differentiate taut crisp woven cloth (CanvasTent: high pitch/bright)
  ; vs soft muffled upholstery (Cushion: lower pitch/bright) via rate, tone, and rip duration.
  if iMat == 10 then
    iFabNorm = limit(((iRawBri - 0.30) * 3.8 + (iBaseF - 125.0) / 70.0) * 0.5, 0.0, 1.0)
    iToneIn  = 6.5 + 14.5 * iFabNorm
    iRateIn  = 210.0 + 250.0 * iFabNorm
    iLenMul  = 1.25 - 0.45 * iFabNorm
  else
    iToneIn  = 12.0
    iRateIn  = 320.0
    iLenMul  = 1.0
  endif
  iLen     = (iHasTear == 1 ? limit((0.18 + 0.28 * sqrt(max(iEs / iGy - 0.45, 0.01))) * iM.iTearLen * iLenMul, 0.16, 0.72) : 0.07)
  p3       = iLen + 0.07

  aRst, kRstStop ResetGate iMyGen
  iAmpSlap = sqrt(iEs) * 1.85 * iGain
  iAmpTear = sqrt(iEs / max(iLen, 0.08)) * 1.52 * iM.iCrackGain * iGain
  aL, aR FractureFibreTear iMat, iBaseF, iV, iAmpSlap, iAmpTear, iLen, iHasTear, \
                           iRateIn, 3.0, iToneIn, 1.0, 1.0
  RouteStereoFrac aL * aRst, aR * aRst, iPan, iDist, 1.20, iDest
  if kRstStop == 1 then
    turnoff
  endif
Done25:
endin

; -----------------------------------------------------------------------------
; instr 26: Brittle Plastic Snap Dispatcher (1-3 razor-sharp polymer whips)
; -----------------------------------------------------------------------------
instr 26
  iMyGen = giBreakGen
  iMat   = int(p4)
  iBaseF = p5
  iS     = p6
  iV     = p7
  iPan   = limit(p8, 0.03, 0.97)
  iDist  = limit(p9, 0.05, 1.0)
  iGain  = p10
  iDest  = int(p11)

  iEs      = iS * iS * iS * iV * iV
  iRtN     = limit(iV / 6.0, 0.08, 2.2)
  iWshr    = 1.0 / (0.35 + iRtN * 1.2)
  iAmpBase = sqrt(iEs) * 1.35 * iGain
  schedule 28, 0.00, 0.095, iBaseF, iAmpBase * 1.55, iV * 1.20, iPan, iDist, iWshr, 0, iDest, 2, iMyGen
  if iEs >= 1.25 then
    iDly2 random 0.009, 0.022
    schedule 28, iDly2, 0.095, iBaseF * random:i(1.12, 1.45), iAmpBase * 1.00, iV, \
      limit(iPan + random:i(-0.08, 0.08), 0.03, 0.97), iDist, iWshr * 0.55, 0, iDest, 2, iMyGen
    if iEs >= 4.5 then
      iDly3 = iDly2 + random:i(0.014, 0.034)
      schedule 28, iDly3, 0.095, iBaseF * random:i(0.90, 1.52), iAmpBase * 0.68, iV * 0.80, \
        limit(iPan + random:i(-0.12, 0.12), 0.03, 0.97), iDist, iWshr * 0.45, 0, iDest, 2, iMyGen
    endif
  endif
  turnoff
endin

; -----------------------------------------------------------------------------
; instr 27: Wood Parameterized Fibrous Skreeek + Crick Cascade + Separation KRAK
;   p4=baseF p5=size p6=vel p7=pan p8=dist p9=gain p10=stiff p11=dest
;   [optional: p12=bright p13=splitDur p14=creakInt p15=creakNoise
;              p16=creakDen p17=hardness p18=crackVol p19=breakResetGen]
; -----------------------------------------------------------------------------
instr 27
  iMyGen = (pcount() >= 19 && p19 >= 0 ? int(p19) : giBreakGen)
  if iMyGen != giBreakGen then
    turnoff
    igoto Done27
  endif
  iBaseF     = p4
  iS         = p5
  iV         = p6
  iPan       = limit(p7, 0.03, 0.97)
  iDist      = limit(p8, 0.05, 1.0)
  iGain      = p9
  iStiff     = p10
  iDest      = int(p11)
  iBright    = (pcount() >= 12 ? limit(p12, 0.10, 1.80) : 0.65)
  iEs        = iS * iS * iS * iV * iV
  iSizeDur   = limit((210.0 / max(iBaseF, 55.0)) ^ 0.48, 0.42, 1.45)
  iSplitDur  = (pcount() >= 13 && p13 > 0.01 ? limit(p13, 0.055, 0.68) : limit((0.12 + 0.075 * sqrt(iEs / 14.0)) * iSizeDur, 0.065, 0.36))
  iCreakInt  = (pcount() >= 14 ? limit(p14, 0.20, 2.40) : 1.25)
  iCreakNz   = (pcount() >= 15 ? limit(p15, 0.10, 2.20) : 1.00)
  iCreakDen  = (pcount() >= 16 ? limit(p16, 0.20, 2.50) : 1.00)
  iHard      = (pcount() >= 17 ? limit(p17, 0.20, 1.00) : 0.70)
  iCrackVol  = (pcount() >= 18 ? limit(p18, 0.15, 2.00) : 1.00)

  ; Balanced, clean wood skreeek headroom so detached planks match its weight right after separation.
  iAmp      = sqrt(iEs) * 0.72 * iGain
  p3        = iSplitDur + 0.05

  aRst, kRstStop ResetGate iMyGen
  aSkL, aSkR FractureWoodSplit iBaseF, iBright, iAmp, iSplitDur, iCreakInt, iCreakNz, iCreakDen, iHard
  RouteStereoFrac aSkL * aRst, aSkR * aRst, iPan, iDist, 1.32, iDest

  ; Parameterized crick cascade:
  ;   - Opening onset crick at t=0
  ;   - 2..12 organic accelerating tension cricks along `0.04 .. 0.84 * iSplitDur`
  ;     (natural 3-5 cricks at 1.0x; dial up to 12 with `woodCricks`, adjust level via `woodCrickVol`)
  ;   - Decisive separation KRAK at `0.86 .. 0.96 * iSplitDur` right before planks drop.
  iCrkBase = iAmp * 0.86 * iCrackVol
  schedule 28, 0, 0.045, iBaseF * random:i(0.82, 1.12), iCrkBase * 0.88, iStiff * (0.75 + 0.45 * iHard), iPan, iDist, 0, 0, iDest, 1, iMyGen
  iNcracks = limit(int((2.0 + 2.4 * (iSplitDur / 0.16) * iCreakDen) + random:i(0, 1.2)), 2, 12)
  iJ = 1
  while iJ <= iNcracks do
    iU   = iJ / (iNcracks + 0.6)
    iDly = limit(iSplitDur * (0.04 + 0.80 * (iU ^ 1.55)) + random:i(-0.006, 0.010) * (0.4 + 0.8 * iU), 0.008, iSplitDur * 0.85)
    iFj  = iBaseF * (0.95 + 2.50 * (iU ^ 1.05)) * random:i(0.80, 1.28)
    ; Mix quieter micro-cricks with sharper splinter snaps organically across the rip.
    iAj  = iCrkBase * (0.38 + 0.65 * (iU ^ 0.65)) * random:i(0.45, 1.20)
    schedule 28, iDly, 0.045, iFj, iAj, iStiff * (0.78 + 0.42 * iHard), limit(iPan + random:i(-0.16, 0.16), 0.03, 0.97), iDist, 0, 0, iDest, 1, iMyGen
    iJ += 1
  od
  ; Final separation snap right as the board breaks free.
  iSnapDly = limit(iSplitDur * random:i(0.86, 0.96), 0.036, iSplitDur)
  schedule 28, iSnapDly, 0.048, iBaseF * random:i(1.08, 1.55), iCrkBase * 1.28, iStiff * (0.85 + 0.40 * iHard), \
    limit(iPan + random:i(-0.10, 0.10), 0.03, 0.97), iDist, 0, 0, iDest, 1, iMyGen
  if kRstStop == 1 then
    turnoff
  endif
Done27:
endin

; -----------------------------------------------------------------------------
; instr 28: Auxiliary Fracture Transients (p11=dest, p12=type, p13=breakResetGen)
;   0 = StoneBlast     (p4=baseF p5=size p6=vel p7=pan p8=dist p9=gain p10=stiff p11=dest)
;   1 = WoodCrack      (p4=freq  p5=amp  p6=stiff p7=pan p8=dist p11=dest)
;   2 = PlasticSnap    (p4=baseF p5=amp  p6=vel p7=pan p8=dist p9=shear p11=dest)
;   3 = IceCrack       (p4=baseF p5=size p6=vel p7=pan p8=dist p9=gain p10=bright p11=dest)
;   4 = CardboardTear  (p4=baseF p5=size p6=vel p7=pan p8=dist p9=gain p10=bright p11=dest)
; -----------------------------------------------------------------------------
instr 28
  iMyGen = (pcount() >= 13 && p13 >= 0 ? int(p13) : giBreakGen)
  if iMyGen != giBreakGen then
    turnoff
    igoto Done28
  endif
  iDest = int(p11)
  iType = (pcount() >= 12 ? int(p12) : 0)
  aRst, kRstStop ResetGate iMyGen
  if iType == 1 then
    aSig FractureWoodCrack p4, p5, p6
    RouteMonoFrac aSig * aRst, p7, p8, 1.32, 19000, 3.0, iDest
  elseif iType == 2 then
    aSig FracturePlasticSnap p4, p5, p6, 12.0, p9
    RouteMonoFrac aSig * aRst, p7, p8, 1.32, 20000, 1.4, iDest
  elseif iType == 3 then
    iAmp = sqrt(p5 * p5 * p5 * p6 * p6) * 1.15 * p9
    aL, aR, iDur FractureIceCrack p4, p5, iAmp, p10
    p3 = iDur
    RouteStereoFrac aL * aRst, aR * aRst, p7, p8, 1.10, iDest
  elseif iType == 4 then
    iAmp = sqrt(p5 * p5 * p5 * p6 * p6) * 2.65 * p9
    aL, aR, iDur FractureCardboardTear p4, p10, iAmp, p5
    p3 = iDur
    RouteStereoFrac aL * aRst, aR * aRst, p7, p8, 1.10, iDest
  else
    iAmp = sqrt(p5 * p5 * p5 * p6 * p6) * 1.30 * p9
    aL, aR FractureStoneBlast p4, iAmp, p10
    RouteStereoFrac aL * aRst, aR * aRst, p7, p8, 0.0, iDest
  endif
  if kRstStop == 1 then
    turnoff
  endif
Done28:
endin

; -----------------------------------------------------------------------------
; Compact fracture events and reset
;   instr 40: maps compact fracture events to instr 20 (including composites 7..15)
;   instr 97: silences active voices cleanly on preset switch / scene reset
; -----------------------------------------------------------------------------
instr 40
  iMat    = limit(int(p4), 0, 15)
  iBaseF  = limit(p5, 60, 2200)
  iSize   = limit(p6, 0.05, 1.0)
  iVel    = limit(p7, 0.5, 20.0)
  iPan    = limit(p8, 0.05, 0.95)
  iBright = limit(p11, 0.1, 1.0)
  iFrang  = (pcount() >= 15 && p15 > 0 ? p15 : 1.0)
  iForce  = limit(iVel / 10.0, 0.12, 1.0)

  if iMat >= 7 then
    iCompA[] fillarray 5, 2, 6, 1, 2, 4, 6, 5, 3
    iCompB[] fillarray 1, 1, 1, 0, 0, 0, 0, 0, 0
    iIdx = limit(iMat - 7, 0, 8)
    schedule 20, 0.000, 0.01, iCompA[iIdx], iBaseF, 0.35, iBright, iSize * 2.0, 0.9, 0.1, 1.2, \
                              3, 165, 0.09, 0.64, 24.0, 0.90, 0.58, 1.0, iForce, iFrang, 0.75, iPan, 0, 1
    schedule 20, 0.014, 0.01, iCompB[iIdx], iBaseF * 0.85, 0.35, iBright, iSize * 2.0, 0.9, 0.1, 1.2, \
                              3, 165, 0.09, 0.64, 24.0, 0.90, 0.58, 1.0, iForce, iFrang, 0.75, iPan, 0, 1
  else
    schedule 20, 0.000, 0.01, iMat, iBaseF, 0.35, iBright, iSize * 2.0, 0.9, 0.1, 1.2, \
                              3, 165, 0.09, 0.64, 24.0, 0.90, 0.58, 1.0, iForce, iFrang, 0.75, iPan, 0, 1
  endif
  turnoff
endin

instr 97
  pset 97, 0, 0.001, 0
  ; Increment global reset generation at i-time into `giBreakGenTbl` so:
  ;   1) Every currently-running voice (`instr 11, 21..28`) fades out cleanly
  ;      over 10 ms via `ResetGate` and self-terminates (including Leather `instr 25`).
  ;   2) Every future-scheduled bounce, crack, or re-break carrying an older
  ;      generation cancels immediately at i-time before producing any sound.
  giBreakGen += 1
  tableiw giBreakGen, 0, giBreakGenTbl
  turnoff3 11
  turnoff3 20
  turnoff3 21
  turnoff3 22
  turnoff3 23
  turnoff3 24
  turnoff3 25
  turnoff3 26
  turnoff3 27
  turnoff3 28
  ; Optional request ID. Acknowledge at k-rate, after turnoff3 has cleared pending notes.
  chnset k(p4), "presetResetDone"
  turnoff
endin

; Helper for latched Cabbage 3 buttons: triggers on any toggle edge via changed2:k.
opcode BreakButton(SChannel:S, iMode:i):void
  schedkwhen changed2:k(chnget:k(SChannel)), 0, 0, 1, 0, 0.01, iMode
endop

; -----------------------------------------------------------------------------
; instr 99: Always-on Host Bus — 3-Zone Spatial Room with Idle Auto-Bypass,
; Dry 3D Channels (`break_1..break_8`), Telemetry (`activeVoices`), SoftLimit.
; -----------------------------------------------------------------------------
instr 99
  BreakButton "break", 0
  BreakButton "testImpact", 1
  BreakButton "impactToBreak", 2

  ; Explicit a-rate variables before `chnset` for CsoundUnity's channel parser.
  aBrk1 SoftLimit gaOut[0]
  aBrk2 SoftLimit gaOut[1]
  aBrk3 SoftLimit gaOut[2]
  aBrk4 SoftLimit gaOut[3]
  aBrk5 SoftLimit gaOut[4]
  aBrk6 SoftLimit gaOut[5]
  aBrk7 SoftLimit gaOut[6]
  aBrk8 SoftLimit gaOut[7]
  chnset aBrk1, "break_1"
  chnset aBrk2, "break_2"
  chnset aBrk3, "break_3"
  chnset aBrk4, "break_4"
  chnset aBrk5, "break_5"
  chnset aBrk6, "break_6"
  chnset aBrk7, "break_7"
  chnset aBrk8, "break_8"

  ; Use k-prefixed variable so CsoundUnity's parser never treats it as an audio channel.
  ; Include `instr 21` (Rayleigh/Elastic burst) and `instr 26` so Rubber & Water report accurately.
  kVoices = active:k(11) + active:k(21) + active:k(22) + active:k(23) + active:k(24) + active:k(25) + active:k(26) + active:k(27) + active:k(28)
  chnset kVoices, "activeVoices"

  kGainDb chnget "outputGain"
  kGain   = (kGainDb <= -23.9 ? 0 : ampdb(limit(kGainDb, -24, 12)))

  ; Keep the stereo mix active for 3.2 seconds after the last signal above the threshold.
  ; A reset shortens the remaining tail to at most 80 ms.
  kLastGen init 0
  kCurGen  tab k(0), giBreakGenTbl
  kBusPeak maxk abs(gaFL) + abs(gaFR), 1, 1
  kTailSec init 0
  if kCurGen != kLastGen then
    kLastGen = kCurGen
    kTailSec = min(kTailSec, 0.08)
  elseif kBusPeak > 1e-6 then
    kTailSec = 3.2
  elseif kTailSec > 0 then
    kTailSec = max(0, kTailSec - 1 / kr)
  endif

  if kTailSec <= 0 then
    out a(0), a(0)
  else
    kGateFade = limit(kTailSec * 4.0, 0, 1)
    aMixL = gaFL * kGain * kGateFade
    aMixR = gaFR * kGain * kGateFade
    aOutL, aOutR SoftLimitPair aMixL, aMixR, 0.94
    out aOutL, aOutR
  endif

  clear gaFL, gaFR
  kSlot = 0
  while kSlot < giOutCount do
    gaOut[kSlot] = 0
    kSlot += 1
  od
endin
</CsInstruments>
<CsScore>
i99 0 z
</CsScore>
</CsoundSynthesizer>
