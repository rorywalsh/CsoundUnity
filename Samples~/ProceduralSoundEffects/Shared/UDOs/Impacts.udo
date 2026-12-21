; SPDX-License-Identifier: MIT
; Two-body collisions, material factory and built-in templates. Material IDs are append-only.
#ifndef CSU_IMPACTS_UDO
#define CSU_IMPACTS_UDO ##

; Preload nested dependencies for the Csound CLI relative path resolver.
#include "Core/Modal.udo"
#include "Core/FractureProfile.udo"
#include "Core/Exciter.udo"
#include "Materials/Metal.udo"
#include "Materials/Wood.udo"
#include "Materials/Glass.udo"
#include "Materials/Stone.udo"
#include "Materials/Plastic.udo"
#include "Materials/Leather.udo"
#include "Materials/Ceramic.udo"
#include "Materials/Rubber.udo"
#include "Materials/Granular.udo"
#include "Materials/Cardboard.udo"
#include "Materials/Fabric.udo"
#include "Materials/Ice.udo"
#include "Elements/Water.udo"

; Architectural principle:
;   A physical collision creates ONE shared contact pressure waveform between
;   two objects A and B. Both bodies react to that exact same pressure signal
;   while returning independent mono audio outputs (aA, aB) so a game engine
;   (e.g. CsoundUnity) can mix them or route each object to its own 3D
;   AudioSource without duplicating contact synthesis or writing per-pair hacks.
;
; Csound 7 idioms used:
;   - Typed user structs (`ImpactBody`, `ImpactEvent`) passed by value so
;     overlapping collision voices capture immutable per-hit parameters.
;   - `OpcodeDef` function-reference field inside `ImpactBody` paired with
;     `create` / `run` / `delete` for polymorphic material dispatch.
;   - Typed UDO signatures (`opcode Name(arg:type, ...):retType`).

; -----------------------------------------------------------------------------
; ImpactBody: immutable physical profile of one colliding object.
;   response : OpcodeDef with signature
;              (aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
;   iPitch   : Lowest modal frequency in Hz (scales inversely with object size).
;   iDecay   : Nominal 60 dB decay time (T60) in seconds.
;   iBright  : Spectral tilt control in 0..1 (higher favours upper modes).
;   iMass    : Object mass in kg (used for reduced-mass contact dynamics).
;   iHard    : Surface hardness in 0..1 (0 = yielding/compliant, 1 = rigid).
;   iGrain   : Surface micro-roughness in 0..1 (drives asperity noise & slip).
;   iLevel   : Linear output calibration trim for balanced pair mixing.
; -----------------------------------------------------------------------------
struct ImpactBody response:OpcodeDef, iPitch, iDecay, iBright, iMass, iHard, iGrain, iLevel

; -----------------------------------------------------------------------------
; ImpactEvent: per-collision gesture state captured at note trigger time.
; Maps directly to Unity Collision data (normal speed, tangential speed, contact).
;   iForce          : Normal impact speed in 0..1 (drives both level & bandwidth).
;   iSlip           : Tangential/glancing component in 0..1 (0 = head-on, 1 = scrape).
;   iArea           : Contact patch size in 0..1 (wide patches attenuate short waves).
;   iPosA, iPosB    : Hit location on each body (0 = clamped corner/edge, 1 = center).
;   iMassScale      : Optional effective-mass multiplier (0.1..4, default 1).
;   iHardnessOffset : Optional contact hardness bias (-1..1, default 0).
; -----------------------------------------------------------------------------
struct ImpactEvent iForce, iSlip, iArea, iPosA, iPosB, iMassScale, iHardnessOffset

; -----------------------------------------------------------------------------
; PairContact: synthesizes the shared contact pressure signal for pair (A, B).
;
; Algorithmic choices:
;   1. Reduced mass `m_red = (mA * mB) / (mA + mB)` ensures a small light striker
;      (e.g. a 75 g metal washer) dominates contact time even against a 24 kg slab,
;      while two multi-kg blocks produce a heavier, wider compression pulse.
;   2. Logarithmic mass normalization spans ~0.05 kg to 25 kg without saturating
;      at 1-2 kg, keeping heavy stone blocks perceptibly weightier than pebbles.
;   3. Series-spring Hertzian compliance (`h_eff = hA*hB / (hA + hB - hA*hB)`)
;      lets a single soft yielding body (e.g. a leather bag) absorb high-frequency
;      ringing even when struck by a metal washer, while keeping soft-on-soft
;      pairs physically bounded above zero.
;   4. Velocity (`iForce`) nonlinearly compresses contact width, boosts the sharp
;      tip pulse, and opens a contact low-pass filter so soft taps sound genuinely
;      rounder and darker rather than just quieter copies of hard slams.
;   5. Rigidity-weighted tangential friction (`iSlip`): rigid surfaces scrape via
;      discrete `SlipDrive` micro-asperities; compliant surfaces slide with a
;      smooth, warm continuous brush (`aBrush`), crossfaded by `iHardness^1.5`.
; -----------------------------------------------------------------------------
opcode PairContact(iA:ImpactBody, iB:ImpactBody, iHit:ImpactEvent):(a,i)
  ; --- 1. Reduced mass and logarithmic mass load (0..1) ---
  iMassA    = max(0.001, iA.iMass)
  iMassB    = max(0.001, iB.iMass)
  iReduced  = iMassA * iMassB / (iMassA + iMassB) * limit(iHit.iMassScale, 0.1, 4)
  iMassNorm = limit(log(1 + iReduced / 0.08) / log(1 + 15.0 / 0.08), 0, 1)

  ; --- 2. Clamp gesture inputs and combine surface compliance & roughness ---
  iForce = limit(iHit.iForce, 0.02, 1)
  iSlip  = limit(iHit.iSlip, 0, 1)
  iArea  = limit(iHit.iArea, 0, 1)
  iPosA  = limit(iHit.iPosA, 0, 1)
  iPosB  = limit(iHit.iPosB, 0, 1)

  ; Elastic series-spring compliance (1/E* = 1/E_A + 1/E_B with k = h/(1-h)).
  iHardA    = limit(iA.iHard, 0.02, 0.995)
  iHardB    = limit(iB.iHard, 0.02, 0.995)
  iPairHard = (iHardA * iHardB) / (iHardA + iHardB - iHardA * iHardB)
  ; Striking near a rigid clamped corner slightly stiffens local contact compliance.
  iCornerStiff = 0.05 * (1 - 0.5 * (iPosA + iPosB))
  iHardness    = limit(iPairHard + iHit.iHardnessOffset + iCornerStiff, 0, 1)
  ; Roughness combines probabilistically: smooth+smooth stays smooth, either rough adds grit.
  iGrain = 1 - (1 - limit(iA.iGrain, 0, 1)) * (1 - limit(iB.iGrain, 0, 1))

  ; --- 3. Hertzian-inspired contact pulse width & compliant-surface absorption ---
  iSoft      = 1 - iHardness
  iVelWidth  = 0.68 + 3.20 * ((1 - iForce) ^ 1.8)
  iMassWidth = 0.74 + 1.65 * iMassNorm
  ; These contributions set contact time before mass and velocity scaling.
  ; [Design] These times control attack colour, not measured contact durations.
  iMinPulseSec    = 0.00010
  iSoftStretchSec = 0.0044
  iAreaStretchSec = 0.0014
  iWidth     = (iMinPulseSec + iSoftStretchSec * (iSoft ^ 2.3) + iAreaStretchSec * (iArea ^ 2)) * iMassWidth * iVelWidth

  ; Normal momentum decreases smoothly as the trajectory becomes more grazing.
  iNormalScale = sqrt(max(0.15, 1 - 0.62 * iSlip^2))
  ; Sub-linear amplitude exponent (0.68) balances the added spectral loudness of high force.
  iWeight = (iForce ^ 0.68) * (0.34 + 0.85 * iMassNorm) * iNormalScale * random:i(0.97, 1.03)

  ; Split momentum into main load pulse and sharp tip pulse (`aTip`).
  ; Tip share scales with `iHardness^2` so soft yielding surfaces never ring hard strikers.
  iHardLaw  = iHardness ^ 2.0
  iEdge     = limit((0.025 + 0.30 * iHardLaw + 0.08 * iGrain * iHardLaw) * (0.08 + 0.95 * (iForce ^ 1.85)), 0.002, 0.58)
  iTipWidth = max(0.000045, iWidth * (0.42 - 0.24 * iForce))

  aLoad ImpactPulse iWeight * (1 - iEdge), iWidth
  aTip  ImpactPulse iWeight * iEdge, iTipWidth

  ; Contact bandwidth tracks both velocity (`iForce^1.75`) and surface rigidity (`iHardness^1.85`).
  iContactCut = min(sr * 0.44, 480 + (450 + 14800 * (iForce ^ 1.75)) * (0.04 + 0.96 * (iHardness ^ 1.85)))
  aDrive butterlp aLoad + aTip, iContactCut

  ; --- 4. Tangential glancing / scraping friction (when iSlip > 0) ---
  if iSlip > 0.001 then
    iSlipStrength = (iForce ^ 1.1) * (0.45 + 0.85 * iMassNorm) * (0.45 + 0.75 * iGrain)
    iSlipWidth    = max(0.00009, iWidth * 0.65)
    iRigidShare   = limit(iHardness ^ 1.5, 0, 1)

    ; Discrete asperity micro-impacts (dominant on rigid rough surfaces like stone).
    aSlide SlipDrive iSlipStrength, iSlipWidth, iGrain, iSlip

    ; Continuous warm rub/brush friction (dominant on compliant surfaces like leather).
    iRubSpan = 0.018 + 0.19 * iSlip
    aRubEnv  transeg 0, iRubSpan * 0.18, 0, 1, iRubSpan * 0.82, -1.6, 0
    aRubRaw  rand 1, random:i(0.001, 0.999)
    aRubHp   butterhp aRubRaw, 180
    iRubCut  = min(sr * 0.36, 400 + 2400 * (iHardness ^ 1.5) + 300 * iForce)
    aRub     butterlp aRubHp, iRubCut
    aBrush   = aRub * aRubEnv * (iSlipStrength * iSlip * 0.048 * sqrt(48000 / sr))

    aDrive = aDrive + (iRigidShare * aSlide * 0.85) + ((1 - iRigidShare) * aBrush)
  endif

  ; --- 5. Brief surface-asperity noise burst injected into contact pressure ---
  if iGrain > 0 then
    iTime    = 0.0028 + 0.015 * iArea + 0.009 * iSoft + 0.006 * iMassNorm
    aEnv     transeg 0, 0.00035, 0, 1, iTime, -3.2, 0
    aDust    rand 1, random:i(0.001, 0.999)
    iDustCut = min(sr * 0.42, 350 + (550 + 11000 * (iForce ^ 1.6)) * (0.05 + 0.95 * (iHardness ^ 1.8)))
    aRough   butterlp aDust, iDustCut
    iDustAmp = iWeight * iGrain * (0.24 * (iForce ^ 1.9)) * (0.12 + 0.88 * (iHardness ^ 1.6))
    aDrive  += iDustAmp * sqrt(48000 / sr) * aRough * aEnv
  endif

  xout(aDrive, iArea)
endop

; -----------------------------------------------------------------------------
; PairResponse: instantiates and runs one body's material UDO via OpcodeDef.
; Per-voice create/run/delete keeps overlapping arbitrary pairs isolated.
; -----------------------------------------------------------------------------
opcode PairResponse(aDrive:a, iBody:ImpactBody, iPos:i, iArea:i):a
  body:Opcode = create(iBody.response)
  aOut = run(body, aDrive, iBody.iPitch, iBody.iDecay, iBody.iBright, iPos, iArea, iBody.iGrain)
  delete(body)
  xout(aOut * iBody.iLevel)
endop

; -----------------------------------------------------------------------------
; ImpactPair: high-level entry point for a two-body collision.
; Generates the contact once and returns separate mono streams (aA, aB) so
; callers can pan, mix, or route each body to an independent 3D AudioSource.
; -----------------------------------------------------------------------------
opcode ImpactPair(iA:ImpactBody, iB:ImpactBody, iHit:ImpactEvent):(a,a)
  aDrive, iPatch PairContact iA, iB, iHit
  aA PairResponse aDrive, iA, limit(iHit.iPosA, 0, 1), iPatch
  aB PairResponse aDrive, iB, limit(iHit.iPosB, 0, 1), iPatch
  xout(aA, aB)
endop

; Bridges numeric material IDs (for Cabbage comboBoxes and Unity C# score
; events) to `ImpactBody` structs, plus a built-in catalog of 24 calibrated
; Csound templates across all 13 canonical materials and a pure value-copy
; scaler (`ScaleImpactBody`). Unity projects pair these with 71 authored
; `ImpactBodyAsset` profiles under `Material Impacts/Resources/ImpactBodies/`.
;
; Canonical material IDs (append-only, aligned with ImpactPairMaterial in
; ImpactBodyAsset.cs so existing enum values never shift):
;   0 = Metal     4 = Plastic   8 = Granular   12 = Water
;   1 = Wood      5 = Leather   9 = Cardboard
;   2 = Glass     6 = Ceramic  10 = Fabric
;   3 = Stone     7 = Rubber   11 = Ice

; -----------------------------------------------------------------------------
; MakeImpactBody: constructs an ImpactBody from canonical material ID (0..12)
; and explicit body parameters. Keep IDs stable across hosts and Unity.
; See Adding a new material in this folder for the registration checklist.
; -----------------------------------------------------------------------------
opcode MakeImpactBody(iMat:i, iPitch:i, iDecay:i, iBright:i, iMass:i, iHard:i, iGrain:i, iLevel:i):ImpactBody
  iM = limit(round(iMat), 0, 12)
  iP = limit(iPitch, 25, 6000)
  iD = limit(iDecay, 0.01, 8.0)
  iB = limit(iBright, 0, 1)
  iW = limit(iMass, 0.005, 200)
  iH = limit(iHard, 0.02, 1)
  iG = limit(iGrain, 0, 1)
  iL = limit(iLevel, 0, 8)

  iBody:ImpactBody init MetalImpact, iP, iD, iB, iW, iH, iG, iL
  if iM == 1 then
    iBody init WoodImpact,      iP, iD, iB, iW, iH, iG, iL
  elseif iM == 2 then
    iBody init GlassImpact,     iP, iD, iB, iW, iH, iG, iL
  elseif iM == 3 then
    iBody init StoneImpact,     iP, iD, iB, iW, iH, iG, iL
  elseif iM == 4 then
    iBody init PlasticImpact,   iP, iD, iB, iW, iH, iG, iL
  elseif iM == 5 then
    iBody init LeatherImpact,   iP, iD, iB, iW, iH, iG, iL
  elseif iM == 6 then
    iBody init CeramicImpact,   iP, iD, iB, iW, iH, iG, iL
  elseif iM == 7 then
    iBody init RubberImpact,    iP, iD, iB, iW, iH, iG, iL
  elseif iM == 8 then
    iBody init GranularImpact,  iP, iD, iB, iW, iH, iG, iL
  elseif iM == 9 then
    iBody init CardboardImpact, iP, iD, iB, iW, iH, iG, iL
  elseif iM == 10 then
    iBody init FabricImpact,    iP, iD, iB, iW, iH, iG, iL
  elseif iM == 11 then
    iBody init IceImpact,       iP, iD, iB, iW, iH, iG, iL
  elseif iM == 12 then
    iBody init WaterImpact,     iP, iD, iB, iW, iH, iG, iL
  endif
  xout(iBody)
endop

; -----------------------------------------------------------------------------
; ImpactBodyPreset: returns an immutable value copy of one authored object.
;   0 = Wood block      6 = Plastic block  12 = Ceramic plate  18 = Dirt ground
;   1 = Metal washer    7 = Leather glove  13 = Plastic bin    19 = Cardboard box
;   2 = Pebble          8 = Wood panel     14 = Leather bag    20 = Cloth cushion
;   3 = Stone block     9 = Steel plate    15 = Basketball     21 = Ice slab
;   4 = Glass tumbler  10 = Stone slab     16 = Bouncy ball    22 = Water puddle
;   5 = Ceramic mug    11 = Glass bottle   17 = Gravel bed     23 = Water shield
; -----------------------------------------------------------------------------
opcode ImpactBodyPreset(iIndex:i):ImpactBody
  iIdx = limit(round(iIndex), 0, 23)
  ; Default fallback initialized to Wood panel; overwritten by the matched branch.
  iBody:ImpactBody init WoodImpact, 58.4, 0.205, 0.28, 12.0, 0.58, 0.28, 1.05
  if iIdx == 0 then
    iBody init WoodImpact,      142,    0.110, 0.38,  0.18,  0.70, 0.24, 1.85 ; Wood block
  elseif iIdx == 1 then
    iBody init MetalImpact,    1765,    0.364, 0.71,  0.075, 0.99, 0.06, 2.00 ; Metal washer (ref)
  elseif iIdx == 2 then
    iBody init StoneImpact,    1180,    0.058, 0.68,  0.18,  0.93, 0.45, 1.50 ; Pebble
  elseif iIdx == 3 then
    iBody init StoneImpact,     275,    0.078, 0.64,  4.00,  0.91, 0.60, 1.00 ; Stone block
  elseif iIdx == 4 then
    iBody init GlassImpact,     620,    0.440, 0.72,  0.22,  0.97, 0.04, 1.55 ; Glass tumbler
  elseif iIdx == 5 then
    iBody init CeramicImpact,   820,    0.210, 0.56,  0.28,  0.93, 0.14, 1.50 ; Ceramic mug
  elseif iIdx == 6 then
    iBody init PlasticImpact,   430,    0.068, 0.52,  0.09,  0.80, 0.07, 1.55 ; Plastic block
  elseif iIdx == 7 then
    iBody init LeatherImpact,   205,    0.044, 0.48,  0.18,  0.36, 0.44, 2.55 ; Leather glove
  elseif iIdx == 8 then
    iBody init WoodImpact,       58.4,  0.205, 0.28, 12.0,   0.58, 0.28, 1.05 ; Wood panel
  elseif iIdx == 9 then
    iBody init MetalImpact,     182.94, 0.780, 0.79,  5.0,   0.95, 0.12, 0.76 ; Steel plate (ref)
  elseif iIdx == 10 then
    iBody init StoneImpact,     165,    0.092, 0.64, 24.0,   0.90, 0.58, 1.00 ; Stone slab
  elseif iIdx == 11 then
    iBody init GlassImpact,     340,    0.360, 0.62,  0.48,  0.96, 0.04, 1.65 ; Glass bottle
  elseif iIdx == 12 then
    iBody init CeramicImpact,   560,    0.250, 0.58,  0.65,  0.92, 0.16, 1.50 ; Ceramic plate
  elseif iIdx == 13 then
    iBody init PlasticImpact,   250,    0.095, 0.46,  0.42,  0.75, 0.08, 1.50 ; Plastic bin
  elseif iIdx == 14 then
    iBody init LeatherImpact,   150,    0.054, 0.44,  1.60,  0.24, 0.48, 2.75 ; Leather bag
  elseif iIdx == 15 then
    iBody init RubberImpact,    108,    0.240, 0.58,  0.62,  0.44, 0.22, 1.35 ; Basketball
  elseif iIdx == 16 then
    iBody init RubberImpact,    285,    0.095, 0.48,  0.08,  0.54, 0.18, 1.50 ; Bouncy ball
  elseif iIdx == 17 then
    iBody init GranularImpact,  185,    0.155, 0.70, 45.0,   0.46, 0.78, 1.45 ; Gravel bed
  elseif iIdx == 18 then
    iBody init GranularImpact,  118,    0.090, 0.34, 80.0,   0.32, 0.48, 1.75 ; Packed dirt
  elseif iIdx == 19 then
    iBody init CardboardImpact, 168,    0.062, 0.44,  0.32,  0.48, 0.38, 1.75 ; Cardboard box
  elseif iIdx == 20 then
    iBody init FabricImpact,    130,    0.065, 0.34,  1.20,  0.14, 0.62, 2.30 ; Cloth cushion
  elseif iIdx == 21 then
    iBody init IceImpact,       320,    0.155, 0.74,  6.00,  0.93, 0.48, 1.40 ; Ice slab
  elseif iIdx == 22 then
    iBody init WaterImpact,     440,    0.460, 0.62,  6.0,   0.16, 0.60, 1.60 ; Water puddle
  else
    iBody init WaterImpact,     520,    0.480, 0.72,  8.0,   0.22, 0.72, 1.55 ; Water shield
  endif
  xout(iBody)
endop

; -----------------------------------------------------------------------------
; ScaleImpactBody: returns a value copy scaled by geometric size and ring time.
; Larger `iSize` lowers pitch (`iPitch / iSize`) while keeping mass independent
; so sound designers can tune size and weight separately.
; -----------------------------------------------------------------------------
opcode ScaleImpactBody(iIn:ImpactBody, iSize:i, iRing:i):ImpactBody
  iBody:ImpactBody init iIn
  iBody.iPitch = iBody.iPitch / limit(iSize, 0.25, 4.0)
  iBody.iDecay = iBody.iDecay * limit(iRing, 0.15, 4.0)
  xout(iBody)
endop

#endif
