<Cabbage>
{
  "widgets": [
    {"type":"form","caption":"Material Pairs","size":{"width":556,"height":620}},
    {"type":"comboBox","id":"materialA","bounds":{"left":12,"top":12,"width":260,"height":30},"items":["A   Metal","A   Wood","A   Glass","A   Stone","A   Plastic","A   Leather","A   Ceramic","A   Rubber","A   Granular (Dirt/Gravel)","A   Cardboard","A   Fabric / Foliage","A   Ice","A   Water"],"caption":"Material resonator for object A (canonical IDs 0..12).",
      "channels":[{"id":"materialA","event":"valueChanged","range":{"defaultValue":0}}]},
    {"type":"comboBox","id":"materialB","bounds":{"left":284,"top":12,"width":260,"height":30},"items":["B   Metal","B   Wood","B   Glass","B   Stone","B   Plastic","B   Leather","B   Ceramic","B   Rubber","B   Granular (Dirt/Gravel)","B   Cardboard","B   Fabric / Foliage","B   Ice","B   Water"],"caption":"Material resonator for object B (canonical IDs 0..12).",
      "channels":[{"id":"materialB","event":"valueChanged","range":{"defaultValue":1}}]},

    {"type":"horizontalSlider","id":"pitchA","bounds":{"left":12,"top":56,"width":260,"height":20},"label":{"text":"Pitch A (Hz)"},"caption":"Fundamental modal frequency of object A (larger objects sound lower).",
      "channels":[{"id":"pitchA","event":"valueChanged","range":{"min":40,"max":2500,"defaultValue":1765,"skew":0.45,"increment":1}}]},
    {"type":"horizontalSlider","id":"decayA","bounds":{"left":12,"top":90,"width":260,"height":20},"label":{"text":"Ring A (s)"},"caption":"Nominal T60 ringing time of object A in seconds.",
      "channels":[{"id":"decayA","event":"valueChanged","range":{"min":0.02,"max":6.0,"defaultValue":0.364,"skew":0.45,"increment":0.005}}]},
    {"type":"horizontalSlider","id":"brightA","bounds":{"left":12,"top":124,"width":260,"height":20},"label":{"text":"Brightness A"},"caption":"Spectral tilt of object A (0 = warm/dark, 1 = crisp/bright).",
      "channels":[{"id":"brightA","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.71,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"massA","bounds":{"left":12,"top":158,"width":260,"height":20},"label":{"text":"Mass A (kg)"},"caption":"Physical mass of object A in kg (shapes reduced-mass contact duration).",
      "channels":[{"id":"massA","event":"valueChanged","range":{"min":0.02,"max":30,"defaultValue":0.075,"skew":0.35,"increment":0.005}}]},
    {"type":"horizontalSlider","id":"hardA","bounds":{"left":12,"top":192,"width":260,"height":20},"label":{"text":"Hardness A"},"caption":"Surface rigidity of object A (0.05 = yielding, 1 = rigid).",
      "channels":[{"id":"hardA","event":"valueChanged","range":{"min":0.05,"max":1,"defaultValue":0.99,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"grainA","bounds":{"left":12,"top":226,"width":260,"height":20},"label":{"text":"Grain A"},"caption":"Surface micro-roughness of object A (contact grit and slip texture).",
      "channels":[{"id":"grainA","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.06,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"levelA","bounds":{"left":12,"top":260,"width":260,"height":20},"label":{"text":"Level A"},"caption":"Linear output trim for object A.",
      "channels":[{"id":"levelA","event":"valueChanged","range":{"min":0,"max":3,"defaultValue":2.0,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"posA","bounds":{"left":12,"top":294,"width":260,"height":20},"label":{"text":"Corner to centre A"},"caption":"Strike position on object A (0 = clamped corner/edge, 1 = free centre).",
      "channels":[{"id":"posA","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.72,"skew":1,"increment":0.01}}]},

    {"type":"horizontalSlider","id":"pitchB","bounds":{"left":284,"top":56,"width":260,"height":20},"label":{"text":"Pitch B (Hz)"},"caption":"Fundamental modal frequency of object B (larger objects sound lower).",
      "channels":[{"id":"pitchB","event":"valueChanged","range":{"min":40,"max":2500,"defaultValue":58.4,"skew":0.45,"increment":1}}]},
    {"type":"horizontalSlider","id":"decayB","bounds":{"left":284,"top":90,"width":260,"height":20},"label":{"text":"Ring B (s)"},"caption":"Nominal T60 ringing time of object B in seconds.",
      "channels":[{"id":"decayB","event":"valueChanged","range":{"min":0.02,"max":6.0,"defaultValue":0.205,"skew":0.45,"increment":0.005}}]},
    {"type":"horizontalSlider","id":"brightB","bounds":{"left":284,"top":124,"width":260,"height":20},"label":{"text":"Brightness B"},"caption":"Spectral tilt of object B (0 = warm/dark, 1 = crisp/bright).",
      "channels":[{"id":"brightB","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.28,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"massB","bounds":{"left":284,"top":158,"width":260,"height":20},"label":{"text":"Mass B (kg)"},"caption":"Physical mass of object B in kg (shapes reduced-mass contact duration).",
      "channels":[{"id":"massB","event":"valueChanged","range":{"min":0.02,"max":30,"defaultValue":12.0,"skew":0.35,"increment":0.005}}]},
    {"type":"horizontalSlider","id":"hardB","bounds":{"left":284,"top":192,"width":260,"height":20},"label":{"text":"Hardness B"},"caption":"Surface rigidity of object B (0.05 = yielding, 1 = rigid).",
      "channels":[{"id":"hardB","event":"valueChanged","range":{"min":0.05,"max":1,"defaultValue":0.58,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"grainB","bounds":{"left":284,"top":226,"width":260,"height":20},"label":{"text":"Grain B"},"caption":"Surface micro-roughness of object B (contact grit and slip texture).",
      "channels":[{"id":"grainB","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.28,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"levelB","bounds":{"left":284,"top":260,"width":260,"height":20},"label":{"text":"Level B"},"caption":"Linear output trim for object B.",
      "channels":[{"id":"levelB","event":"valueChanged","range":{"min":0,"max":3,"defaultValue":1.05,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"posB","bounds":{"left":284,"top":294,"width":260,"height":20},"label":{"text":"Corner to centre B"},"caption":"Strike position on object B (0 = clamped corner/edge, 1 = free centre).",
      "channels":[{"id":"posB","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.85,"skew":1,"increment":0.01}}]},

    {"type":"horizontalSlider","id":"force","bounds":{"left":12,"top":340,"width":260,"height":20},"label":{"text":"Velocity / Force"},"caption":"Normal impact speed (controls both loudness and contact bandwidth).",
      "channels":[{"id":"force","event":"valueChanged","range":{"min":0.05,"max":1,"defaultValue":0.78,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"slip","bounds":{"left":284,"top":340,"width":260,"height":20},"label":{"text":"Glancing / Slip"},"caption":"Tangential scrape component (0 = head-on, 1 = strong graze/slide).",
      "channels":[{"id":"slip","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"area","bounds":{"left":12,"top":374,"width":260,"height":20},"label":{"text":"Contact area"},"caption":"Contact patch width (wider patches favour lower bending modes).",
      "channels":[{"id":"area","event":"valueChanged","range":{"min":0,"max":1,"defaultValue":0.05,"skew":1,"increment":0.01}}]},
    {"type":"horizontalSlider","id":"outputGain","bounds":{"left":12,"top":408,"width":260,"height":20},"label":{"text":"Output gain (dB)"},"caption":"Master 2D audition gain in dB (0 dB = unity, -24 dB = mute).",
      "channels":[{"id":"outputGain","event":"valueChanged","range":{"min":-24,"max":12,"defaultValue":0,"skew":1,"increment":0.5}}]},
    {"type":"comboBox","id":"listen","bounds":{"left":284,"top":402,"width":260,"height":30},"items":["Both objects","A only","B only"],"caption":"Audition one object in 2D while both still shape the shared contact pressure.",
      "channels":[{"id":"listen","event":"valueChanged","range":{"defaultValue":0}}]},

    {"type":"button","id":"hit","bounds":{"left":12,"top":450,"width":260,"height":34},"label":{"text":"Hit"},
      "channels":[{"id":"hit","event":"valueChanged","range":{"defaultValue":0}}]},
    {"type":"button","id":"multiHit","bounds":{"left":284,"top":450,"width":260,"height":34},"label":{"text":"Multiple hits (8x)"},
      "channels":[{"id":"multiHit","event":"valueChanged","range":{"defaultValue":0}}]},
    {"type":"button","id":"strengths","bounds":{"left":12,"top":492,"width":260,"height":34},"label":{"text":"Three velocities"},
      "channels":[{"id":"strengths","event":"valueChanged","range":{"defaultValue":0}}]},
    {"type":"button","id":"positions","bounds":{"left":284,"top":492,"width":260,"height":34},"label":{"text":"Corner to centre (B)"},
      "channels":[{"id":"positions","event":"valueChanged","range":{"defaultValue":0}}]},
    {"type":"button","id":"allMaterials","bounds":{"left":12,"top":534,"width":532,"height":34},"label":{"text":"Audition all 13 materials (0..12)"},
      "channels":[{"id":"allMaterials","event":"valueChanged","range":{"defaultValue":0}}]}
  ],
  "pluginId": "MtP3"
}
</Cabbage>

<CsoundSynthesizer>
<CsOptions>
-n -d -m0
</CsOptions>
<CsInstruments>
; SPDX-License-Identifier: MIT
; =============================================================================
; MaterialImpacts.csd — Two-Body 8-Material Procedural Impact Engine (Csound 7)
; =============================================================================
; Stable Public API Contract (designed for non-breaking internal DSP upgrades):
;
;   1. Inspector / Cabbage 3 Channels (serialized directly by CsoundUnityPreset):
;      - Body A: materialA (0..12), pitchA, decayA, brightA, massA, hardA, grainA, levelA, posA
;      - Body B: materialB (0..12), pitchB, decayB, brightB, massB, hardB, grainB, levelB, posB
;      - Gesture/Mix: force, slip, area, outputGain, listen (0..2)
;      - Buttons: hit, multiHit, strengths, positions, allMaterials
;
;   2. Named Audio & Telemetry Channels (for Unity CsoundUnityChild 3D routing):
;      - `bodyA`, `bodyB`         : always-dry mono buses for 2-emitter demo scenes.
;      - `impact_1` .. `impact_16`: always-dry mono 3D emitter pool (dest=0 -> 2D mix,
;                                   1..16 -> impact_N, supports up to 16 3D emitters).
;      - `activeVoices`           : read-only k-rate count of active collision voices.
;
;   3. Score Entry Points (for Unity C# SendScoreEvent; zero dependency on UI state):
;      - `instr 10` (preset IDs, p4..p16, optional series token p17):
;          i 10 0 0.01  presetA presetB  force slip area posA posB  sizeA ringA sizeB ringB  destA destB
;      - `instr 11` (explicit bodies, p4..p26, optional series token p27):
;          i 11 0 0.01  matA pitchA decayA brightA massA hardA grainA levelA
;                       matB pitchB decayB brightB massB hardB grainB levelB
;                       force slip area posA posB  destA destB
;
;   Canonical Material IDs (append-only, aligned with Shared/UDOs/Impacts.udo):
;      0=Metal  1=Wood  2=Glass  3=Stone  4=Plastic  5=Leather  6=Ceramic  7=Rubber
;      8=Granular  9=Cardboard  10=Fabric  11=Ice  12=Water
; =============================================================================
ksmps = 32
nchnls = 2
0dbfs = 1
seed 0

#include "../Shared/UDOs/Fractures.udo"
#include "../Shared/UDOs/Core/SoftLimit.udo"

; Voice caps guard DSP budget during extreme physics bursts.
; instr 10/11 are brief contact exciters; instr 50 holds persistent vibrating
; body resonators so rapid re-strikes inject energy directly into live modes.
; instr 20/21/22 provide coherent 3D/2D fractures on the same engine (0 idle CPU).
maxalloc 10, 48
maxalloc 11, 48
maxalloc 20, 64
maxalloc 21, 16
maxalloc 22, 128
maxalloc 23, 16
maxalloc 24, 16
maxalloc 25, 16
maxalloc 26, 24
maxalloc 27, 16
maxalloc 28, 32

; Global routing buses (cleared every k-cycle at the end of instr 99).
giOutCount  = 16
giBodySlots = 24
; One owner and at most one fading predecessor per slot.
maxalloc 50, giBodySlots * 2

; Timing & capacity contract published once at init time (instr 0) so C#
; spatial pools (ImpactAudioEngine) read the exact values via GetChannel()
; at startup instead of duplicating magic constants that could drift out of sync.
giHoldMin        = 0.32
giHoldFixed      = 0.14
giHoldSlipScale  = 0.26
giHoldDecayScale = 1.50
; Tail fade applied just before a body's deadline, scaled with its decay: a long
; resonance needs a longer ramp than a short tick to be let down without a chop.
giFadeMin        = 0.02
giFadeScale      = 0.18
giFadeMax        = 0.20
; Ring-down given to a resonator whose slot has just been handed to a newer strike.
giHandover       = 0.04
giFracBounceMult = 2.40
giFracSpreadOff  = 0.65
giFracRingMult   = 1.25
giFracMinHold    = 2.15
giFracMaxHold    = 4.20

chnset giHoldMin,        "holdMin"
chnset giHoldFixed,      "holdFixed"
chnset giHoldSlipScale,  "holdSlipScale"
chnset giHoldDecayScale, "holdDecayScale"
chnset giBodySlots,      "bodySlotCount"
chnset giFracBounceMult, "fracBounceMult"
chnset giFracSpreadOff,  "fracSpreadOff"
chnset giFracRingMult,   "fracRingMult"
chnset giFracMinHold,    "fracMinHold"
chnset giFracMaxHold,    "fracMaxHold"

gaBodyA     init 0
gaBodyB     init 0
gaMixA      init 0
gaMixB      init 0
gaOut[]     init giOutCount
gaImpactGain init 1

; Persistent body-resonator pool (enables true physical re-excitation).
; Metadata lives in per-field GEN02 tables written via `tableiw` (strictly i-time,
; immediately visible across Body A & Body B calls in the same i-pass) and read
; live at k-rate inside `instr 50` & exciters via `tab`. Storing exact fields
; eliminates hash/float32 collisions and guarantees that changing level, bright,
; grain, position, or area spawns a fresh resonator instead of inheriting stale
; frozen parameters from an earlier strike.
gaSlotDrive[] init giBodySlots
giSlotEnd     ftgen 0, 0, 32, -2, 0
giSlotRelease ftgen 0, 0, 32, -2, 0
giSlotGen     ftgen 0, 0, 32, -2, 0
giSlotDest    ftgen 0, 0, 32, -2, 0
giSlotSide    ftgen 0, 0, 32, -2, 0
giSlotMat     ftgen 0, 0, 32, -2, 0
giSlotPitch   ftgen 0, 0, 32, -2, 0
giSlotDecay   ftgen 0, 0, 32, -2, 0
giSlotBright  ftgen 0, 0, 32, -2, 0
giSlotGrain   ftgen 0, 0, 32, -2, 0
giSlotLevel   ftgen 0, 0, 32, -2, 0
giSlotPos     ftgen 0, 0, 32, -2, 0
giSlotArea    ftgen 0, 0, 32, -2, 0

; Material ID lookup for built-in presets 0..23 (mirrors Impacts.udo).
giPresetMat[] fillarray 1, 0, 3, 3, 2, 6, 4, 5, \
                        1, 0, 3, 2, 6, 4, 5, \
                        7, 7, 8, 8, 9, 10, 11, 12, 12

; Sequence generation token: starting a new UI audition cancels only pending steps
; of an old audition while allowing active ringing bodies to finish naturally.
giSeries   init 0


; -----------------------------------------------------------------------------
; AcquireBodySlot
; Finds an already-ringing persistent resonator (`instr 50`) matching ALL frozen
; physical parameters of this body so rapid identical re-strikes inject energy
; directly into live vibrating modes (real re-excitation).
; If any frozen parameter changed (level, brightness, pitch, decay, pos, area,
; grain), allocates a fresh slot (letting the prior tail finish naturally) while
; excluding `iExcludeSlot` so Body B can never steal Body A's slot at full load.
; Returns `(iSlot, iGen)` so exciters verify generation before writing drive.
; -----------------------------------------------------------------------------
opcode AcquireBodySlot(iMat:i, iPitch:i, iDecay:i, iBright:i, iMass:i, iHard:i, \
                       iGrain:i, iLevel:i, iPos:i, iArea:i, iDest:i, iIsB:i, \
                       iHoldDur:i, iExcludeSlot:i):(i, i)
  ; Both bodies shape the excitation. Only audible bodies need a resonator.
  if iLevel <= 0 then
    iSlot = -1
    iGen = -1
    igoto NoVoice
  endif
  iNow   = times:i()
  iDestI = limit(round(iDest), 0, giOutCount)
  iPitTol = max(0.5, iPitch * 0.002)

  iMatch = -1
  iFree  = -1
  iSteal = -1
  iMinR  = 9999
  iIdx   = 0
  while iIdx < giBodySlots do
    if iIdx != iExcludeSlot then
      iEnd = tab_i(iIdx, giSlotEnd)
      iRem = iEnd - iNow
      if iRem > 0.005 then
        if tab_i(iIdx, giSlotDest) == iDestI \
           && tab_i(iIdx, giSlotSide) == iIsB \
           && tab_i(iIdx, giSlotMat) == iMat \
           && abs(tab_i(iIdx, giSlotPitch)  - iPitch)  <= iPitTol \
           && abs(tab_i(iIdx, giSlotDecay)  - iDecay)  <= 0.005 \
           && abs(tab_i(iIdx, giSlotBright) - iBright) <= 0.01 \
           && abs(tab_i(iIdx, giSlotGrain)  - iGrain)  <= 0.01 \
           && abs(tab_i(iIdx, giSlotLevel)  - iLevel)  <= 0.01 \
           && abs(tab_i(iIdx, giSlotPos)    - iPos)    <= 0.08 \
           && abs(tab_i(iIdx, giSlotArea)   - iArea)   <= 0.08 then
          iMatch = iIdx
          igoto SlotFound
        endif
        if iRem < iMinR && tab_i(iIdx, giSlotRelease) <= iNow then
          iMinR  = iRem
          iSteal = iIdx
        endif
      elseif iFree < 0 && tab_i(iIdx, giSlotRelease) <= iNow then
        iFree = iIdx
      endif
    endif
    iIdx += 1
  od

SlotFound:
  if iMatch >= 0 then
    ; Re-excite existing live resonator: extend its deadline without restarting modes.
    iSlot   = iMatch
    iGen    = tab_i(iSlot, giSlotGen)
    iCurEnd = tab_i(iSlot, giSlotEnd)
    tableiw max(iCurEnd, iNow + iHoldDur), iSlot, giSlotEnd
  else
    ; During a full handover, preserve both generations and skip the new request.
    iSlot = (iFree >= 0 ? iFree : iSteal)
    if iSlot < 0 then
      iGen = -1
      igoto NoVoice
    endif
    if tab_i(iSlot, giSlotEnd) > iNow then
      tableiw iNow + giHandover + 1 / kr, iSlot, giSlotRelease
    endif
    iGen  = tab_i(iSlot, giSlotGen) + 1
    tableiw iGen,            iSlot, giSlotGen
    tableiw iDestI,          iSlot, giSlotDest
    tableiw iIsB,            iSlot, giSlotSide
    tableiw iMat,            iSlot, giSlotMat
    tableiw iPitch,          iSlot, giSlotPitch
    tableiw iDecay,          iSlot, giSlotDecay
    tableiw iBright,         iSlot, giSlotBright
    tableiw iGrain,          iSlot, giSlotGrain
    tableiw iLevel,          iSlot, giSlotLevel
    tableiw iPos,            iSlot, giSlotPos
    tableiw iArea,           iSlot, giSlotArea
    tableiw iNow + iHoldDur, iSlot, giSlotEnd
    ; Csound ties held notes with equal p1, bypassing the previous note's release.
    ; Alternate two IDs per slot so the old modes can ring down for giHandover.
    iVoice = 50 + (iSlot + 1) * 0.01 + (iGen % 2) * 0.001
    schedule iVoice, 0, -1, iSlot, iGen, iMat, iPitch, iDecay, iBright, iMass, iHard, iGrain, iLevel, iPos, iArea, iDestI, iIsB
  endif
NoVoice:
  xout(iSlot, iGen)
endop

; -----------------------------------------------------------------------------
; RouteBody: routes one mono body signal to either the 2D mix bus (dest <= 0)
; or one of the 16 dry 3D pool channels (dest = 1..16), always
; mirroring to `gaBodyA` / `gaBodyB` for 2-object dry monitoring.
; -----------------------------------------------------------------------------
opcode RouteBody(aSig:a, iDest:i, iIsB:i):void
  if iIsB == 0 then
    gaBodyA += aSig
  else
    gaBodyB += aSig
  endif
  iSlot = round(iDest)
  if iSlot >= 1 && iSlot <= giOutCount then
    gaOut[iSlot - 1] += aSig * gaImpactGain
  else
    if iIsB == 0 then
      gaMixA += aSig
    else
      gaMixB += aSig
    endif
  endif
endop

; -----------------------------------------------------------------------------
; instr 2: UI audition dispatcher (reads Cabbage/Inspector channels at trigger
; time and spawns immutable score voices via instr 11 or instr 10).
;   p4 = 0: Single Hit (current Inspector A & B)
;   p4 = 1: Multiple hits (8 hits in ~3.5 s with realistic velocity/position scatter)
;   p4 = 2: Three velocities (0.22 / 0.56 / 0.95)
;   p4 = 3: Corner to centre on B (posB = 0.0 / 0.5 / 1.0)
;   p4 = 4: Audition all 13 materials as example pairs via ImpactBodyPreset
; -----------------------------------------------------------------------------
instr 2
  giSeries += 1
  iSeries = giSeries

  if p4 == 4 then
    ; Representative pairs across all 13 canonical materials (0..12):
    ; Metal, Wood, Glass, Stone, Plastic, Leather, Ceramic, Rubber, Granular, Cardboard, Fabric, Ice, Water
    iHomA[] fillarray 1, 0,  4,  2,  6,  7,  5, 16,  2,  0,  0,  1,  2
    iHomB[] fillarray 9, 8, 11, 10, 13, 14, 12, 15, 17, 19, 20, 21, 22
    iStep = 0
    while iStep < 13 do
      iDelay = iStep * 1.15
      schedule 10, iDelay, 0.01, iHomA[iStep], iHomB[iStep], chnget:i("force"), chnget:i("slip"), \
               chnget:i("area"), chnget:i("posA"), chnget:i("posB"), 1, 1, 1, 1, 0, 0, iSeries
      iStep += 1
    od
  else
    iMatA    = chnget:i("materialA")
    iPitchA  = chnget:i("pitchA")
    iDecayA  = chnget:i("decayA")
    iBrightA = chnget:i("brightA")
    iMassA   = chnget:i("massA")
    iHardA   = chnget:i("hardA")
    iGrainA  = chnget:i("grainA")
    iLevelA  = chnget:i("levelA")
    iPosA    = chnget:i("posA")

    iMatB    = chnget:i("materialB")
    iPitchB  = chnget:i("pitchB")
    iDecayB  = chnget:i("decayB")
    iBrightB = chnget:i("brightB")
    iMassB   = chnget:i("massB")
    iHardB   = chnget:i("hardB")
    iGrainB  = chnget:i("grainB")
    iLevelB  = chnget:i("levelB")
    iPosB    = chnget:i("posB")

    iBaseForce = chnget:i("force")
    iSlip      = chnget:i("slip")
    iArea      = chnget:i("area")

    iCount = (p4 == 0 ? 1 : (p4 == 1 ? 8 : 3))
    iStep  = 0
    iTime  = 0
    while iStep < iCount do
      if p4 == 0 then
        iF = iBaseForce
        iPB = iPosB
        iPA = iPosA
        iDelay = 0
      elseif p4 == 1 then
        ; Organic uneven multi-hit burst (~8 hits over ~3.4 s) for polyphony audition.
        iF     = limit(iBaseForce * random:i(0.55, 1.05), 0.12, 1.0)
        iPA    = limit(iPosA + random:i(-0.18, 0.18), 0, 1)
        iPB    = limit(iPosB + random:i(-0.22, 0.22), 0, 1)
        iDelay = iTime
        iTime += random:i(0.24, 0.62)
      elseif p4 == 2 then
        iF     = (iStep == 0 ? 0.22 : (iStep == 1 ? 0.56 : 0.95))
        iPA    = iPosA
        iPB    = iPosB
        iDelay = iStep * 1.10
      else
        iF     = iBaseForce
        iPA    = iPosA
        iPB    = iStep * 0.5
        iDelay = iStep * 1.10
      endif
      schedule 11, iDelay, 0.01, \
               iMatA, iPitchA, iDecayA, iBrightA, iMassA, iHardA, iGrainA, iLevelA, \
               iMatB, iPitchB, iDecayB, iBrightB, iMassB, iHardB, iGrainB, iLevelB, \
               iF, iSlip, iArea, iPA, iPB, 0, 0, iSeries
      iStep += 1
    od
  endif
  turnoff
endin

; -----------------------------------------------------------------------------
; instr 10: Preset-ID collision exciter (fast score API using Impacts.udo).
; Generates one shared physical contact pulse (`PairContact`) and feeds it into
; persistent live body resonators (`instr 50`) for genuine re-excitation.
;   p4=presetA, p5=presetB, p6=force, p7=slip, p8=area, p9=posA, p10=posB,
;   p11=sizeA, p12=ringA, p13=sizeB, p14=ringB, p15=destA (0..16), p16=destB (0..16),
;   p17=optional series token (0 = external C# call, never cancelled by UI).
; -----------------------------------------------------------------------------
instr 10
  iSeries = (pcount() >= 17 ? p17 : 0)
  if iSeries > 0 && iSeries != giSeries then
    turnoff
    igoto Done
  endif
  iIdxA = limit(round(p4), 0, 23)
  iIdxB = limit(round(p5), 0, 23)
  iMatA = giPresetMat[iIdxA]
  iMatB = giPresetMat[iIdxB]
  iA:ImpactBody = ScaleImpactBody(ImpactBodyPreset(iIdxA), (p11 > 0 ? p11 : 1), (p12 > 0 ? p12 : 1))
  iB:ImpactBody = ScaleImpactBody(ImpactBodyPreset(iIdxB), (p13 > 0 ? p13 : 1), (p14 > 0 ? p14 : 1))
  iSlip  = limit(p7, 0, 1)
  iArea  = limit(p8, 0, 1)
  iPosA  = limit(p9, 0, 1)
  iPosB  = limit(p10, 0, 1)
  iDestA = (pcount() >= 15 ? p15 : 0)
  iDestB = (pcount() >= 16 ? p16 : 0)
  iHit:ImpactEvent init p6, iSlip, iArea, iPosA, iPosB, 1.0, 0.0

  ; Exciter only needs to live for the contact pulse + tangential slip burst.
  p3     = max(0.055, 0.040 + 0.24 * iSlip)
  iHoldA = max(giHoldMin, giHoldFixed + giHoldSlipScale * iSlip + giHoldDecayScale * iA.iDecay)
  ; A body asked to play at zero level rings nothing, so it frees its slot at once
  ; instead of reserving one for the length of a tail it will never have.
  iHoldB = (iB.iLevel <= 0.0001 ? 0 : \
           max(giHoldMin, giHoldFixed + giHoldSlipScale * iSlip + giHoldDecayScale * iB.iDecay))

  aDrive, iPatch PairContact iA, iB, iHit
  iSlotA, iGenA AcquireBodySlot iMatA, iA.iPitch, iA.iDecay, iA.iBright, iA.iMass, iA.iHard, iA.iGrain, iA.iLevel, iPosA, iPatch, iDestA, 0, iHoldA, -1
  iSlotB, iGenB AcquireBodySlot iMatB, iB.iPitch, iB.iDecay, iB.iBright, iB.iMass, iB.iHard, iB.iGrain, iB.iLevel, iPosB, iPatch, iDestB, 1, iHoldB, iSlotA

  ; Stolen slots must not receive the previous contact's slip tail.
  if iSlotA >= 0 then
    if tab:k(iSlotA, giSlotGen) == iGenA then
      gaSlotDrive[iSlotA] += aDrive
    endif
  endif
  if iSlotB >= 0 then
    if tab:k(iSlotB, giSlotGen) == iGenB then
      gaSlotDrive[iSlotB] += aDrive
    endif
  endif
Done:
endin

; -----------------------------------------------------------------------------
; instr 11: Full Physical collision exciter (primary Unity C# & Inspector API).
; Captures all 23 collision parameters at i-time; feeds the shared `PairContact`
; waveform into persistent live `instr 50` body resonators for phase-coherent
; re-excitation on repeated strikes.
;   p4..p11  : Body A (mat, pitch, decay, bright, mass, hard, grain, level)
;   p12..p19 : Body B (mat, pitch, decay, bright, mass, hard, grain, level)
;   p20..p24 : Event  (force, slip, area, posA, posB)
;   p25..p26 : Spatial destinations (destA, destB: 0 = 2D stereo mix, 1..16 = impact_N)
;   p27      : Optional series token (0 = external C# call, never cancelled by UI)
; -----------------------------------------------------------------------------
instr 11
  iSeries = (pcount() >= 27 ? p27 : 0)
  if iSeries > 0 && iSeries != giSeries then
    turnoff
    igoto Done
  endif
  iMatA  = limit(round(p4), 0, 12)
  iMatB  = limit(round(p12), 0, 12)
  iA:ImpactBody = MakeImpactBody(iMatA, p5,  p6,  p7,  p8,  p9,  p10, p11)
  iB:ImpactBody = MakeImpactBody(iMatB, p13, p14, p15, p16, p17, p18, p19)
  iSlip  = limit(p21, 0, 1)
  iArea  = limit(p22, 0, 1)
  iPosA  = limit(p23, 0, 1)
  iPosB  = limit(p24, 0, 1)
  iDestA = (pcount() >= 25 ? p25 : 0)
  iDestB = (pcount() >= 26 ? p26 : 0)
  iHit:ImpactEvent init p20, iSlip, iArea, iPosA, iPosB, 1.0, 0.0

  p3     = max(0.055, 0.040 + 0.24 * iSlip)
  iHoldA = max(giHoldMin, giHoldFixed + giHoldSlipScale * iSlip + giHoldDecayScale * iA.iDecay)
  ; A body asked to play at zero level rings nothing, so it frees its slot at once
  ; instead of reserving one for the length of a tail it will never have.
  iHoldB = (iB.iLevel <= 0.0001 ? 0 : \
           max(giHoldMin, giHoldFixed + giHoldSlipScale * iSlip + giHoldDecayScale * iB.iDecay))

  aDrive, iPatch PairContact iA, iB, iHit
  iSlotA, iGenA AcquireBodySlot iMatA, iA.iPitch, iA.iDecay, iA.iBright, iA.iMass, iA.iHard, iA.iGrain, iA.iLevel, iPosA, iPatch, iDestA, 0, iHoldA, -1
  iSlotB, iGenB AcquireBodySlot iMatB, iB.iPitch, iB.iDecay, iB.iBright, iB.iMass, iB.iHard, iB.iGrain, iB.iLevel, iPosB, iPatch, iDestB, 1, iHoldB, iSlotA

  ; Stolen slots must not receive the previous contact's slip tail.
  if iSlotA >= 0 then
    if tab:k(iSlotA, giSlotGen) == iGenA then
      gaSlotDrive[iSlotA] += aDrive
    endif
  endif
  if iSlotB >= 0 then
    if tab:k(iSlotB, giSlotGen) == iGenB then
      gaSlotDrive[iSlotB] += aDrive
    endif
  endif
Done:
endin

; -----------------------------------------------------------------------------
; instr 50: Persistent Physical Body Resonator (1 live modal/fluid body per slot)
; Runs until the slot deadline or handover, allowing rapid repeated
; hits on the same object to re-excite its already-oscillating modal bank with
; genuine phase interaction and warm nonlinear over-excitation.
; -----------------------------------------------------------------------------
instr 50
  iSlot = p4
  iGen  = p5
  iBody:ImpactBody = MakeImpactBody(p6, p7, p8, p9, p10, p11, p12, p13)
  iPos  = p14
  iArea = p15
  iDest = p16
  iIsB  = p17

  ; A newer strike owns this slot once the generation moves on. Ring down over
  ; giHandover and leave the drive to the note that now owns the slot.
  kCurGen tab k(iSlot), giSlotGen
  kOwn    = (kCurGen == iGen ? 1 : 0)
  kRel    init 1
  if kOwn == 0 then
    kRel = max(kRel - 1 / (giHandover * kr), 0)
  endif

  ; Consume accumulated contact drive for this k-block and clear immediately.
  aDrive = 0
  if kOwn == 1 then
    aDrive = gaSlotDrive[iSlot]
    gaSlotDrive[iSlot] = 0
  endif

  aRaw  PairResponse aDrive, iBody, iPos, iArea

  ; Subtle physical nonlinear bloom when modal energy builds up across rapid
  ; strikes (warm harmonic shimmer & gentle compression on over-excited modes).
  aEnv  follow2 abs(aRaw), 0.004, 0.095
  aOver = limit(aEnv * 2.8, 0, 0.90)
  aOut  = aRaw + (tanh(aRaw * (1.0 + 2.6 * aOver)) - aRaw) * 0.50

  ; Tail fade before the live deadline, long enough for this body's decay.
  ; Initialize interp at 1 so the first k-block never ramps up from 0 at larger ksmps.
  iFade = limit(giFadeMin + giFadeScale * iBody.iDecay, giFadeMin, giFadeMax)
  kEnd  tab k(iSlot), giSlotEnd
  kRem  = kEnd - times:k()
  kFade = limit(kRem / iFade, 0, 1)
  RouteBody aOut * interp(kFade, 0, 0, 1) * interp(kRel, 0, 0, 1), iDest, iIsB

  if kOwn == 0 && kRel <= 0 then
    turnoff
  endif
  if kOwn == 1 && kRem <= 0 then
    turnoff
  endif
endin

; -----------------------------------------------------------------------------
; instr 20: Coherent 3D/2D Physical Fracture Dispatcher (p4..p25, optional p26..p30)
; Uses the exact same `Shared/UDOs/Fractures.udo` modular UDOs & generation-checked
; 64-slot `StoreFracCtx`/`CheckFracCtx` as BreakingObjects.csd, routing mono dry
; to `gaOut[dest-1]` (`impact_1..impact_16`) for 3D emitters.
; -----------------------------------------------------------------------------
instr 20
  iMat      = limit(round(p4), 0, 12)
  iBaseF    = limit(p5, 50, 2400)
  iBright   = limit(p7 * 1.15, 0.10, 1.60)
  iMass     = limit(p8, 0.03, 30.0)
  iFloorHrd = limit(p17, 0.05, 1.0)
  iForce    = limit(p20, 0.08, 1.0)
  iFrangIn  = limit(p21, 0.001, 4.0)
  iHeight   = limit(p22, 0.15, 2.50)
  iDest     = int(p24)
  iGen      = (pcount() >= 26 ? int(p26) : 0)

  iOrigSize = (pcount() >= 28 && p28 > 0.01 ? p28 : limit(0.48 + 0.16 * log(1 + iMass * 2.5), 0.48, 0.96))
  iS        = (pcount() >= 27 && p27 > 0.004 ? p27 : iOrigSize)
  iV        = (iGen == 0 ? (2.4 + 6.8 * iForce) * (0.68 + 0.45 * sqrt(iHeight)) : limit(iForce * 8.0, 0.5, 14.0))

  if iGen == 0 || pcount() < 30 || p29 < 0 then
    iCtx, iCtxGen StoreFracCtx p4, p5, p6, p7, p8, p9, p10, p11, p12, p13, p14, p15, p16, p17, p18, p19
  else
    iCtx    = int(p29)
    iCtxGen = int(p30)
  endif

  iM:FractureMaterial = FractureMaterialProfile(iMat)
  iGain     = 0.135
  iFlBounce = 0.25 + 0.75 * iFloorHrd
  iRest     = limit(iM.iRest * iFlBounce, 0.06, 0.85)
  iEs       = iS * iS * iS * iV * iV
  iFrag     = limit(iM.iFrag * iFrangIn, 0, 4)
  iMode     = iM.iMode
  iBreaks   = (iMode == 1 || iMode == 2 || iMode == 4 ? 0 : (iFrag >= 0.02 ? 1 : 0))

  ; 0. Coherent Material Impacts initial blow at t=0 (skipped when ImpactSurface already played it).
  if iGen == 0 && p25 < 0.5 then
    iBlowDec = (iMat == 2 ? min(p6, 0.032) : (iMat == 9 ? min(p6, 0.025) : (iMat == 1 ? min(p6, 0.055) : (iMode == 1 ? min(p6, 0.22) : min(p6, 0.065 + 0.12 * p6)))))
    iBlowFrc = (iMat == 9 ? 0.18 : (iMat == 1 ? 0.72 : 0.92))
    schedule 11, 0, 0.01, \
      p4,  p5,  iBlowDec, p7,  p8,  p9,  p10, p11, \
      p12, p13, p14, p15, p16, p17, p18, p19, \
      limit(iForce * iBlowFrc, 0.15, 1.0), 0.12, 0.24, 0.65, 0.65, iDest, iDest, 0
  endif

  ; Precompute parameterized Wood Skreeek timing & expressiveness on Gen 0.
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

  iNmax     = 2 + 65.0 * iFrag * sqrt(iEs / 300.0)
  iNr       random 0.65, 1.35
  iN        = max(2, int(24.0 * (1 - exp(-(iNmax * iNr) / 24.0))))
  if iMat == 1 && iGen == 0 then
    iWoodCap = (iMass < 0.40 ? 3 : 6)
    iN = limit(int(2 + 3.0 * iFrag * iForce * random:i(0.85, 1.15)), 2, iWoodCap)
  elseif iMat == 9 && iGen == 0 then
    iN = 0
  elseif iMat == 2 && iMass >= 0.75 && iGen == 0 then
    iN = limit(iN + 6, 15, 24)
  elseif (iMat == 3 || iMat == 8) && iGen == 0 then
    iN = limit(iN, 5, 12)
  elseif iMat == 11 && iGen == 0 then
    iN = limit(iN, 5, 11)
  elseif iGen > 0 then
    iN = min(iN, 6)
  endif

  iNdiv     = max(iN, 1)
  iEf       = min(0.80 * iEs, iM.iGc * 1.1e-5 * iS * iS * (iNdiv ^ 0.60))
  iEf       = (iMode == 3 ? 0.48 * iEs : iEf)
  iEk       = max(iEs - iEf, 0)
  iMatGain  = (iMat == 2 ? 3.10 : (iMat == 6 ? 1.70 : (iMat == 11 ? 1.35 : 1.0)))
  iAmpK     = sqrt(iEk / iNdiv) * 2.6 * iGain * iMatGain

  ; Large Glass Window Pane (mass >= 1.8 kg, Gen 0): 2 clearly separated secondary pane collapses.
  if iMat == 2 && iMass >= 1.8 && iGen == 0 && iBreaks == 1 then
    iDlyCol1 random 0.36, 0.50
    iDlyCol2 = iDlyCol1 + random:i(0.42, 0.62)
    schedule 20, iDlyCol1, 0.01, \
      2, 440, 0.08, max(p7, 0.90), 1.10, p9, p10, p11, \
      p12, p13, p14, p15, p16, p17, p18, p19, \
      limit(iForce * 0.94, 0.28, 0.98), limit(iFrangIn * 1.15, 0.4, 3.0), iHeight * 0.88, \
      0.5, iDest, 0, 0, iS * 0.88, iOrigSize, iCtx, iCtxGen
    schedule 20, iDlyCol2, 0.01, \
      2, 520, 0.07, max(p7, 0.92), 0.85, p9, p10, p11, \
      p12, p13, p14, p15, p16, p17, p18, p19, \
      limit(iForce * 0.84, 0.24, 0.92), limit(iFrangIn * 1.15, 0.4, 3.0), iHeight * 0.78, \
      0.5, iDest, 0, 0, iS * 0.76, iOrigSize, iCtx, iCtxGen
  endif

  if iBreaks == 1 then
    schedule 21, 0, 0.03, (iMat == 2 ? max(iBaseF * 2.2, 1200) : iBaseF), iS, iM.iStiff, sqrt(iEf) * 0.90, iDest, 0
  endif

  iMu = iEs / (max(iM.iGc, 1.0) * 2.0e-3)
  if iBreaks == 1 && iGen == 0 && iMu > 1 && iM.iDust > 0.5 && iMat != 11 && iMat != 1 && iMat != 9 then
    iDen       = limit(300 * iM.iDust * (iMu ^ 0.30), 400, 26000)
    iDustBoost = (iMat == 2 ? (iMass >= 0.75 ? 1.95 : 1.55) : (iMat == 6 ? 1.25 : 1.0))
    iAmpD      = limit(sqrt(iEk / iNdiv) * 6.0 * (iM.iDust / 14.0) * min(1, (iMu - 1) ^ 0.45) * iDustBoost, 0, 14)
    iFcD       = (iMat == 2 ? limit((iMass >= 0.75 ? 6400 : max(iBaseF, 900) * iM.iStiff * 5.8), 3400, min(9800, sr * 0.38)) \
                            : limit(iBaseF * iM.iStiff * 9.0, 900, sr * 0.38))
    schedule 23, 0, 0.42, iDen, iFcD, iAmpD * iGain, iDest
  endif

  if iMode == 3 && iBreaks == 1 && iGen == 0 then
    schedule 26, 0, 0.01, iMat, iBaseF, iS, iV, iGain, iDest
  endif
  if iMat == 1 && iBreaks == 1 && iGen == 0 then
    schedule 27, 0, 0.01, iBaseF, iS, iV, iGain, 1.0, iDest, \
      iWCreakBri, iWoodSplitDur, iWCreakInt, iWCreakNoise, iWCreakDen, iWHard, iWCrackVol
  endif
  if iMat == 9 && iBreaks == 1 && iGen == 0 then
    schedule 28, 0, 0.38, iBaseF, iS, iV, iGain, iBright, iDest, 4
  endif
  if (iMat == 3 || iMat == 8) && iBreaks == 1 && iGen == 0 then
    schedule 28, 0, 0.18, iBaseF, iS, iV, iGain, iM.iStiff, iDest, 0
  endif
  if iMat == 11 && iBreaks == 1 && iGen == 0 then
    schedule 28, 0, 0.56, iBaseF, iS, iV, iGain, iBright, iDest, 3
  endif

  if iBreaks == 0 then
    if iMode == 1 then
      iPlateGain = (iFrangIn < 0.75 ? 0.80 : limit(0.76 - 0.28 * (iFrangIn - 0.75), 0.28, 0.76))
      iPlateTail = (iFrangIn < 0.75 ? 1.00 : limit(0.88 - 0.34 * (iFrangIn - 0.75), 0.32, 0.88))
      schedule 24, 0, 0.01, iBaseF, iS, iV, iBright, iGain * iPlateGain, iDest, iPlateTail
      if iFrangIn >= 0.75 then
        iMetalN = limit(int(3 + 2.8 * (iFrangIn - 0.50) * (0.45 + 0.55 * iForce)), 3, 7)
        iCk = 0
        while iCk < iMetalN do
          iFracM = (iCk < 2 ? random:i(0.32, 0.56) : random:i(0.11, 0.30))
          iCsM   = max(iS * iFracM, 0.02)
          iCvM   = iV * iRest * random:i(0.35, 0.88) * ((iCsM / iS) ^ -0.22)
          iFlM   = limit((0.10 + 0.14 * sqrt(iHeight)) * random:i(0.72, 1.38), 0.08, 0.42)
          iDlyM  = (iCk < 2 ? random:i(0.085, 0.210) : random:i(0.140, 0.360))
          schedule 22, iDlyM, 0.01, \
            0, iBaseF, iCsM, iOrigSize, iGain * 1.45 * (0.45 + 0.55 * iForce), iBright, \
            1, iCvM, iFlM, 0, 0.001, iFloorHrd, iDest, iCtx, iCtxGen
          iCk += 1
        od
      elseif iForce >= 0.72 then
        iCsM = iS * random:i(0.12, 0.22)
        iCvM = iV * iRest * random:i(0.35, 0.75)
        iFlM = limit((0.10 + 0.12 * sqrt(iHeight)) * random:i(0.75, 1.30), 0.08, 0.36)
        schedule 22, random:i(0.10, 0.24), 0.01, \
          0, iBaseF, iCsM, iOrigSize, iGain * 1.05 * iForce, iBright, \
          1, iCvM, iFlM, 0, 0.001, iFloorHrd, iDest, iCtx, iCtxGen
      endif
    elseif iMode == 2 then
      schedule 25, 0, 0.01, iMat, iBaseF, iS, iV, iGain * 1.85, iDest, p7
    else
      schedule 21, 0, 0.12, iBaseF, iS, iMat, sqrt(iEs) * 0.65 * iGain, iDest, 1
    endif
  else
    iTau  = 1.17
    iP    = 1 - iTau
    if iMat == 1 || iMat == 9 then
      iSmin = 0.30
      iSmax = 0.82
    elseif iMat == 3 || iMat == 8 then
      iSmin = 0.18
      iSmax = 0.84
    elseif iMat == 11 then
      iSmin = (iMass < 0.6 ? 0.14 : 0.22)
      iSmax = (iMass < 0.6 ? 0.65 : 0.78)
    elseif iMat == 2 then
      iSmin = (iMass >= 0.75 ? 0.080 : 0.085)
      iSmax = (iMass >= 0.75 ? 0.860 : 0.720)
    elseif iMat == 6 then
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
        iFrac random 0.52, 0.82
      elseif iMat == 2 && iMass >= 0.75 && iGen == 0 && iI < 3 then
        iFrac random 0.54, 0.86
      elseif iMat == 2 && iMass >= 0.75 && iGen == 0 && iI < 9 then
        iFrac random 0.038, 0.095
      elseif (iMat == 3 || iMat == 8) && iGen == 0 && iI < 3 then
        iFrac random 0.48, 0.84
      elseif iMat == 11 && iGen == 0 && iI < 3 then
        iFrac random 0.42, 0.76
      else
        iFrac = (iSmin ^ iP + iU * (iSmax ^ iP - iSmin ^ iP)) ^ (1 / iP)
      endif
      iCs = max(iS * iFrac, 0.004)
      if (iMat == 1 || iMat == 9) && iGen == 0 then
        iCv = iV * (iI < 2 ? random:i(0.68, 0.96) : random:i(0.45, 0.80))
      else
        iCv = iV * iRest * random:i(0.25, 1.00) * ((iCs / iS) ^ -0.30)
      endif

      if iMat == 4 then
        iFly = limit(0.095 + 2 * iCv * random:i(0.35, 1.05) / 9.81, 0.095, 0.85)
        iDly random 0.055, 0.145
      elseif iMat == 1 && iGen == 0 then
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
      endif

      iSizeExp  = (iMat == 3 || iMat == 8 ? 0.12 : 0.35)
      iPieceAmp = iAmpK * ((iCs / iS) ^ iSizeExp) * (iMat == 4 ? 1.35 : 1.0)
      schedule 22, iDly, 0.01, \
        iMat, iBaseF, iCs, iOrigSize, iPieceAmp, iBright, \
        iGen + 1, iCv, iFly, 0, iFrangIn, iFloorHrd, iDest, iCtx, iCtxGen
      iI += 1
    od
  endif
  turnoff
endin

instr 21
  if p9 >= 0.5 then
    p3 = 0.12
    aSig FractureElasticBurst p6, p4, p7, 0.65
  else
    p3 = 0.025
    aSig FractureRayleighClick p4, p5, p6, p7
  endif
  RouteBody aSig, int(p8), 0
endin

instr 22
  iMat      = int(p4)
  iBaseF    = p5
  iS        = p6
  iOrigSize = p7
  iAmp      = p8
  iBright   = p9
  iGen      = int(p10)
  iV        = p11
  iFly      = p12
  iNb       = int(p13)
  iFrangIn  = p14
  iFloorHrd = limit(p15, 0.05, 1.0)
  iDest     = int(p16)
  iCtx      = (pcount() >= 17 ? int(p17) : -1)
  iCtxGen   = (pcount() >= 18 ? int(p18) : 0)
  iCtxValid = CheckFracCtx(iCtx, iCtxGen)

  iSizeFrac   = limit(iS / max(iOrigSize, 0.01), 0.06, 1.0)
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

  if iWantImpact == 1 then
    iOrig:ImpactBody, iFlr:ImpactBody LoadFracCtx iCtx
    iHitForce = limit((iV / 8.5) * (0.45 + 0.55 * (iSizeFrac ^ 0.40)), 0.08, 0.96)
    if iMat == 1 && iNb == 0 then
      iHitForce = limit(max(iHitForce, 0.42), 0.42, 0.78)
    endif
    aPiece, aFlr, iDur FracturePieceImpact iMat, iOrig, iFlr, iHitForce, iSizeFrac, iNb
    iPieceTrim = (iMat == 0 ? 1.60 : (iMat == 1 ? 1.12 : (iMat == 9 ? 1.05 : (iMat == 3 || iMat == 8 ? 1.35 : (iMat == 11 ? 1.30 : 1.05)))))
    iBncDecay  = (iMat == 1 ? (0.84 ^ iNb) : (0.74 ^ iNb))
    iGainB = iPieceTrim * iBncDecay
    p3 = iDur
    RouteBody aPiece * iGainB, iDest, 0
    RouteBody aFlr   * iGainB, iDest, 1
  else
    aDry, iDur FractureShard iMat, iBaseF, iS, iOrigSize, iAmp, iBright, iGen, iNb, iFloorHrd
    p3 = iDur
    RouteBody aDry, iDest, 0
  endif

  iM:FractureMaterial = FractureMaterialProfile(iMat)
  iRest = limit(iM.iRest * (0.25 + 0.75 * iFloorHrd), 0.06, 0.85)
  iVn   = iV * iRest
  iMaxB = (iMat == 9 ? 2 : (iMat == 1 ? 5 : (iMat == 11 ? 5 : (iMat == 0 ? 7 : (iMat == 3 || iMat == 8 ? 6 : 10)))))
  if iNb < iMaxB && iVn > 0.12 && iAmp > 1.8e-3 then
    iCanBrk = (iM.iFrag * iFrangIn >= 0.02 && iFloorHrd > 0.42 && iGen < 4 && (iMat == 2 || iMat == 6 || iMat == 3) ? 1 : 0)
    if iCanBrk == 1 && (iS * iVn * iVn) > (iM.iGc * 3.0e-3) then
      if iCtxValid == 1 then
        schedule 20, iFly, 0.01, \
          LoadFracCtxRaw(iCtx, 0),  LoadFracCtxRaw(iCtx, 1),  LoadFracCtxRaw(iCtx, 2),  LoadFracCtxRaw(iCtx, 3), \
          LoadFracCtxRaw(iCtx, 4),  LoadFracCtxRaw(iCtx, 5),  LoadFracCtxRaw(iCtx, 6),  LoadFracCtxRaw(iCtx, 7), \
          LoadFracCtxRaw(iCtx, 8),  LoadFracCtxRaw(iCtx, 9),  LoadFracCtxRaw(iCtx, 10), LoadFracCtxRaw(iCtx, 11), \
          LoadFracCtxRaw(iCtx, 12), LoadFracCtxRaw(iCtx, 13), LoadFracCtxRaw(iCtx, 14), LoadFracCtxRaw(iCtx, 15), \
          limit(iVn / 8.0, 0.10, 1.0), iFrangIn, 0.6, 0.5, iDest, 1, \
          iGen, iS, iOrigSize, iCtx, iCtxGen
      else
        schedule 20, iFly, 0.01, \
          iMat, iBaseF, 0.3, iBright / 1.15, 0.5, 0.9, 0.1, 1.0, \
          3, 165, 0.09, 0.6, 20.0, iFloorHrd, 0.5, 1.0, \
          limit(iVn / 8.0, 0.10, 1.0), iFrangIn, 0.6, 0.5, iDest, 1, \
          iGen, iS, iOrigSize, -1, 0
      endif
    else
      if iMat == 0 then
        iFly2 = limit(iFly * iRest * random:i(0.76, 0.94), 0.018, 0.48)
      elseif iMat == 1 || iMat == 9 then
        iFly2 = limit(iFly * random:i(0.54, 0.78), 0.024, 0.34)
      else
        iVup2 = (iMat == 4 ? random:i(0.22, 0.78) : random:i(0.12, 0.68))
        iFly2 = limit(2 * iVn * iVup2 / 9.81, 0.012, 0.85)
      endif
      schedule 22, iFly, 0.01, \
        iMat, iBaseF, iS, iOrigSize, iAmp * iRest * 0.92, iBright, \
        iGen, iVn, iFly2, iNb + 1, iFrangIn, iFloorHrd, iDest, iCtx, iCtxGen
    endif
  endif
endin

instr 23
  aL, aR FractureDustCloud p4, p5, p6, p3
  RouteBody (aL + aR) * 0.7071, int(p7), 0
endin

instr 24
  iBaseF     = p4 * random:i(0.85, 1.18)
  iS         = p5
  iV         = p6
  iBright    = p7
  iGain      = p8
  iDest      = int(p9)
  iTailScale = (pcount() >= 10 ? limit(p10, 0.25, 1.25) : 1.0)
  iEs        = iS * iS * iS * iV * iV
  iTailU     random 0, 1
  iTailVar   = 0.088 * (10.5 ^ (iTailU ^ 1.35)) * iTailScale
  iFoldDur   = limit((0.19 + 0.22 * sqrt(iEs / 20.0)) * (0.76 + 0.48 * iTailU) * random:i(0.86, 1.16) * iTailScale, 0.14, 0.62)
  aDryL, aDryR, iDur FractureMetalPlate iBaseF, sqrt(iEs) * iGain, iBright, iFoldDur, iGain, iTailVar, \
                                        1.4, 3.2, 0.85, 0.36, 1.0, 1.0, 0.85
  p3 = iDur
  RouteBody (aDryL + aDryR) * 0.7071, iDest, 0
endin

instr 25
  iMat    = int(p4)
  iBaseF  = p5
  iS      = p6
  iV      = p7
  iGain   = p8
  iDest   = int(p9)
  iRawBri = (pcount() >= 10 ? limit(p10, 0.10, 1.0) : 0.45)
  iM:FractureMaterial = FractureMaterialProfile(iMat)
  iGy      = max(iM.iGy, 1.0)
  iEs      = iS * iS * iS * iV * iV
  iHasTear = (iEs >= iGy * 0.45 ? 1 : 0)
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
  aL, aR FractureFibreTear iMat, iBaseF, iV, sqrt(iEs) * 1.85 * iGain, \
                           sqrt(iEs / max(iLen, 0.08)) * 1.52 * iM.iCrackGain * iGain, \
                           iLen, iHasTear, iRateIn, 3.0, iToneIn, 1.0, 1.0
  RouteBody (aL + aR) * 0.7071, iDest, 0
endin

instr 26
  iBaseF = p5
  iS     = p6
  iV     = p7
  iGain  = p8
  iDest  = int(p9)
  iEs      = iS * iS * iS * iV * iV
  iWshr    = 1.0 / (0.35 + limit(iV / 6.0, 0.08, 2.2) * 1.2)
  iAmpBase = sqrt(iEs) * 1.35 * iGain
  schedule 28, 0.00, 0.095, iBaseF, iAmpBase * 1.55, iV * 1.20, iWshr, 0, iDest, 2
  if iEs >= 1.25 then
    iDly2 random 0.009, 0.022
    schedule 28, iDly2, 0.095, iBaseF * random:i(1.12, 1.45), iAmpBase, iV, iWshr * 0.55, 0, iDest, 2
  endif
  turnoff
endin

instr 27
  iBaseF    = p4
  iS        = p5
  iV        = p6
  iGain     = p7
  iStiff    = p8
  iDest     = int(p9)
  iBright   = (pcount() >= 10 ? limit(p10, 0.10, 1.80) : 0.65)
  iEs       = iS * iS * iS * iV * iV
  iSizeDur  = limit((210.0 / max(iBaseF, 55.0)) ^ 0.48, 0.42, 1.45)
  iSplitDur = (pcount() >= 11 && p11 > 0.01 ? limit(p11, 0.055, 0.68) : limit((0.12 + 0.075 * sqrt(iEs / 14.0)) * iSizeDur, 0.065, 0.36))
  iCreakInt = (pcount() >= 12 ? limit(p12, 0.20, 2.40) : 1.25)
  iCreakNz  = (pcount() >= 13 ? limit(p13, 0.10, 2.20) : 1.00)
  iCreakDen = (pcount() >= 14 ? limit(p14, 0.20, 2.50) : 1.00)
  iHard     = (pcount() >= 15 ? limit(p15, 0.20, 1.00) : 0.70)
  iCrackVol = (pcount() >= 16 ? limit(p16, 0.15, 2.00) : 1.00)

  iAmp      = sqrt(iEs) * 0.72 * iGain
  p3        = iSplitDur + 0.05
  aSkL, aSkR FractureWoodSplit iBaseF, iBright, iAmp, iSplitDur, iCreakInt, iCreakNz, iCreakDen, iHard
  RouteBody (aSkL + aSkR) * 0.7071, iDest, 0

  iCrkBase = iAmp * 0.86 * iCrackVol
  schedule 28, 0, 0.045, iBaseF * random:i(0.82, 1.12), iCrkBase * 0.88, iStiff * (0.75 + 0.45 * iHard), 0, 0, iDest, 1
  iNcracks = limit(int((2.0 + 2.4 * (iSplitDur / 0.16) * iCreakDen) + random:i(0, 1.2)), 2, 12)
  iJ = 1
  while iJ <= iNcracks do
    iU   = iJ / (iNcracks + 0.6)
    iDly = limit(iSplitDur * (0.04 + 0.80 * (iU ^ 1.55)) + random:i(-0.006, 0.010) * (0.4 + 0.8 * iU), 0.008, iSplitDur * 0.85)
    iFj  = iBaseF * (0.95 + 2.50 * (iU ^ 1.05)) * random:i(0.80, 1.28)
    iAj  = iCrkBase * (0.38 + 0.65 * (iU ^ 0.65)) * random:i(0.45, 1.20)
    schedule 28, iDly, 0.045, iFj, iAj, iStiff * (0.78 + 0.42 * iHard), 0, 0, iDest, 1
    iJ += 1
  od
  iSnapDly = limit(iSplitDur * random:i(0.86, 0.96), 0.036, iSplitDur)
  schedule 28, iSnapDly, 0.048, iBaseF * random:i(1.08, 1.55), iCrkBase * 1.28, iStiff * (0.85 + 0.40 * iHard), 0, 0, iDest, 1
endin

; p9 = dest, p10 = type (0=StoneBlast, 1=WoodCrack, 2=PlasticSnap, 3=IceCrack, 4=CardboardTear)
instr 28
  iDest = int(p9)
  iType = (pcount() >= 10 ? int(p10) : 0)
  if iType == 1 then
    aSig FractureWoodCrack p4, p5, p6
    RouteBody aSig, iDest, 0
  elseif iType == 2 then
    aSig FracturePlasticSnap p4, p5, p6, 12.0, p7
    RouteBody aSig, iDest, 0
  elseif iType == 3 then
    iAmp = sqrt(p5 * p5 * p5 * p6 * p6) * 1.15 * p7
    aL, aR, iDur FractureIceCrack p4, p5, iAmp, p8
    p3 = iDur
    RouteBody (aL + aR) * 0.7071, iDest, 0
  elseif iType == 4 then
    iAmp = sqrt(p5 * p5 * p5 * p6 * p6) * 2.65 * p7
    aL, aR, iDur FractureCardboardTear p4, p8, iAmp, p5
    p3 = iDur
    RouteBody (aL + aR) * 0.7071, iDest, 0
  else
    iAmp = sqrt(p5 * p5 * p5 * p6 * p6) * 1.30 * p7
    aL, aR FractureStoneBlast p4, iAmp, p8
    RouteBody (aL + aR) * 0.7071, iDest, 0
  endif
endin

; -----------------------------------------------------------------------------
; instr 97: Clean voice reset on preset switch / scene reset (silences all live
; `instr 50` modal slots via generation bump + releases any active fracture tails).
; -----------------------------------------------------------------------------
instr 97
  pset 97, 0, 0.001, 0
  iIdx = 0
  while iIdx < giBodySlots do
    tableiw tab_i(iIdx, giSlotGen) + 1, iIdx, giSlotGen
    tableiw 0, iIdx, giSlotRelease
    tableiw 0, iIdx, giSlotEnd
    iIdx += 1
  od
  turnoff3 50
  turnoff2i 50, 0, 0
  ; Cancel all pending future scheduled impacts & fracture shard bounces as well as active ones.
  turnoff3 10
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
  turnoff2 20, 0, 1
  turnoff2 21, 0, 1
  turnoff2 22, 0, 1
  turnoff2 23, 0, 1
  turnoff2 24, 0, 1
  turnoff2 25, 0, 1
  turnoff2 26, 0, 1
  turnoff2 27, 0, 1
  turnoff2 28, 0, 1
  ; Optional request ID. Acknowledge at k-rate, after turnoff3 has cleared pending notes.
  chnset k(p4), "presetResetDone"
  turnoff
endin

; Helper for latched Cabbage 3 buttons: triggers on any toggle edge via changed2:k.
opcode PairButton(SChannel:S, iMode:i):void
  schedkwhen changed2:k(chnget:k(SChannel)), 0, 0, 2, 0, 0.01, iMode
endop

; -----------------------------------------------------------------------------
; instr 99: Always-on host bus — watches UI buttons, publishes dry 3D channels
; (`bodyA`, `bodyB`, `impact_1..impact_16`), reports `activeVoices`, and renders
; the 2D stereo mix with a unity-gain SoftLimit.
; -----------------------------------------------------------------------------
instr 99
  gaImpactGain SpatialMuteGain chnget:k("impactMute")

  PairButton "hit", 0
  PairButton "multiHit", 1
  PairButton "strengths", 2
  PairButton "positions", 3
  PairButton "allMaterials", 4

  ; Publish dry mono channels for Unity CsoundUnityChild 3D emitters.
  ; Assign to explicit a-rate variables before `chnset` so CsoundUnity's CSD
  ; parser reliably discovers every named audio channel (`aVar, "name"`).
  aOutA SoftLimit gaBodyA
  aOutB SoftLimit gaBodyB
  aImp1  SoftLimit gaOut[0]
  aImp2  SoftLimit gaOut[1]
  aImp3  SoftLimit gaOut[2]
  aImp4  SoftLimit gaOut[3]
  aImp5  SoftLimit gaOut[4]
  aImp6  SoftLimit gaOut[5]
  aImp7  SoftLimit gaOut[6]
  aImp8  SoftLimit gaOut[7]
  aImp9  SoftLimit gaOut[8]
  aImp10 SoftLimit gaOut[9]
  aImp11 SoftLimit gaOut[10]
  aImp12 SoftLimit gaOut[11]
  aImp13 SoftLimit gaOut[12]
  aImp14 SoftLimit gaOut[13]
  aImp15 SoftLimit gaOut[14]
  aImp16 SoftLimit gaOut[15]
  chnset aOutA, "bodyA"
  chnset aOutB, "bodyB"
  chnset aImp1,  "impact_1"
  chnset aImp2,  "impact_2"
  chnset aImp3,  "impact_3"
  chnset aImp4,  "impact_4"
  chnset aImp5,  "impact_5"
  chnset aImp6,  "impact_6"
  chnset aImp7,  "impact_7"
  chnset aImp8,  "impact_8"
  chnset aImp9,  "impact_9"
  chnset aImp10, "impact_10"
  chnset aImp11, "impact_11"
  chnset aImp12, "impact_12"
  chnset aImp13, "impact_13"
  chnset aImp14, "impact_14"
  chnset aImp15, "impact_15"
  chnset aImp16, "impact_16"

  ; Read-only telemetry for profiling and emitter pool diagnostics.
  ; Use k-prefixed variable so CsoundUnity's parser never treats it as an audio channel.
  kVoices = active:k(50) + active:k(21) + active:k(22) + active:k(23) + active:k(24) + active:k(25) + active:k(26) + active:k(27) + active:k(28)
  chnset kVoices, "activeVoices"

  ; 2D audition mix with A/B listen selector and SoftLimit.
  ; outputGain is in dB (0 dB = unity), so Csound CLI runs cleanly without a UI host.
  kListen chnget "listen"
  kGainDb chnget "outputGain"
  kGain   = (kGainDb <= -23.9 ? 0 : ampdb(limit(kGainDb, -24, 12)))
  kA portk (kListen == 2 ? 0 : 1), 0.004, 1
  kB portk (kListen == 1 ? 0 : 1), 0.004, 1

  aDry = (kA * gaMixA + kB * gaMixB) * kGain
  aOutL, aOutR SoftLimitPair aDry, aDry, 0.92
  out aOutL, aOutR

  ; Clear all per-block accumulation buses.
  clear gaBodyA, gaBodyB, gaMixA, gaMixB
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
