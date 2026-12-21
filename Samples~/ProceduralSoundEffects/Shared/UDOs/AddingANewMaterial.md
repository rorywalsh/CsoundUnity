# Adding a new material

This walkthrough builds a **cork stopper**. Start with a preset if another sound already comes close. Continue to the second example if you need to change the way the body rings. Both examples work without changing the shipped material IDs.

## 1. Create a cork preset in Unity

1. In a folder you own under `Assets`, choose **Create → CsoundUnity → Procedural SFX → Impact Body Asset**. Name it `Cork_Stopper`. The **Material** field selects an acoustic model. A Unity rendering material only changes the appearance.
2. Set **Material** to **Wood** and **Breakability** to **Unbreakable**. This gives the stopper a short wooden knock and makes it selectable only as a **Surface** in Breaking Objects. Enter the starting values below. These are sound-design choices for a short, soft knock. No cork measurements were used. The Inspector ranges cover all materials, so start with small changes near the suggested values.

| Field | Start | Inspector range | Lower than the starting value | Higher than the starting value |
| --- | --- | --- | --- | --- |
| Pitch | 310 Hz | 25–6000 Hz | A deeper knock suggests a larger stopper. | A higher tap suggests a smaller stopper. |
| Decay | 0.045 s | 0.01–8 s | The ring dies away sooner, leaving a dry tap. | The ring lasts longer and the stopper sounds more like a wooden block. |
| Brightness | 0.18 | 0–1 | The ring sounds darker and more muffled. | Higher tones stand out and the ring sounds clearer. |
| Mass | 0.025 kg | 0.005–200 kg | A lighter, shorter contact. | A heavier, longer contact. The difference becomes subtle once the stopper is much heavier than the striker. |
| Hardness | 0.24 | 0.02–1 | A softer, more rounded start to the knock. | A sharper click at the instant of contact. |
| Grain | 0.35 | 0–1 | A smoother tap with less surface noise. | A rougher tap with more audible friction, especially when sliding. |
| Level | 1.5 | 0–8 | The stopper gets quieter. At 0, the stopper is silent even though it still affects the strike. | The stopper gets louder relative to the other body. |

3. In the 2D **Material Impacts** scene, add this asset to **Extra Bodies** on `MaterialImpactsDemo` before entering Play. Alternatively, save it in `Assets/MySounds/Resources/ImpactBodies` to let both workbenches discover it. Give each asset a unique filename.
4. Set Body A to **Metal → Metal Washer** and Body B to **Wood → Cork Stopper**. The filter follows the model. Choose **B only**, set **Variation** to 0 and press **Space** a few times. Keep Play Mode running. In the Project window, select `Cork_Stopper` and change **Decay** in the Inspector. Click back in the Game view and press **Space** after each change. Compare 0.02 s, 0.045 s and 0.18 s, then restore 0.045 s. Each new hit reads the asset. A sequence already in progress keeps its original settings.

   **Editing tip.** Change one field at a time. If you have assigned a **Source Preset**, turn off **Live From Source Preset** to hear edits to the local **Body** fields. Asset edits can persist after Play Mode. Use a copy when experimenting with a supplied preset.

   **Listening tip.** Compare **Hardness** and **Brightness** separately. Listen to the first click for Hardness and the ring that follows for Brightness. Switch to **Both** to hear how Mass, Hardness and Grain affect the contact shared by the two bodies. Level only changes the volume of the stopper.

5. In 3D, assign the asset to **Body Asset** on `ImpactSurface`. If **Sync Mass From Rigidbody** is on, set the Rigidbody mass to 0.025 kg too. To use the authored mass instead, turn off that option. Breakability filters the browser. Add `BreakableSurface` only to objects you want to break in gameplay.

## 2. Give cork its own sound

Create `Examples` next to `Shared`. Save these two files there. This is a separate instrument for testing a new response. It leaves the Unity preset above on the Wood model until you register a new ID.

**Cork.udo**

~~~csound
#ifndef MY_CORK_UDO
#define MY_CORK_UDO ##
#ifndef CSU_CORE_MODAL_UDO
#include "../Shared/UDOs/Core/Modal.udo"
#endif

opcode CorkImpact(aDrive:a, iPitch:i, iDecay60:i, iBright:i, iPos:i, iArea:i, iGrain:i):a
  ; [Design] A broad strike damps the edge. Grain adds a higher, shorter tap.
  iEdgeWeight = (0.12 + 0.35 * iBright) * (1 - 0.7 * iArea)
  iEdgeWeight *= 0.5 + abs(iPos - 0.5)
  aBody DrivenMode aDrive, iPitch, iDecay60, 0.65, 0.25
  aEdge DrivenMode aDrive, iPitch * 2.68, iDecay60 * 0.48, iEdgeWeight, 0.25
  aTap DrivenMode aDrive, iPitch * 4.1, iDecay60 * 0.22, 0.18 * iGrain, 0.25
  xout(aBody + aEdge + aTap)
endop
#endif
~~~

**Cork.csd**

~~~csound
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
sr = 48000
ksmps = 32
nchnls = 2
0dbfs = 1
#include "../Shared/UDOs/Impacts.udo"
#include "Cork.udo"

instr 1
  iWasher:ImpactBody = ImpactBodyPreset(1)
  iCork:ImpactBody init CorkImpact, 310, p4, 0.18, 0.025, 0.24, 0.35, 1.5
  iHit:ImpactEvent init 0.72, 0.05, 0.18, 0.5, 0.7, 1, 0
  aWasher, aCork ImpactPair iWasher, iCork, iHit
  out aCork * 0.3, aCork * 0.3
endin
</CsInstruments>
<CsScore>
i 1 0 1 0.045
i 1 1 1 0.18
</CsScore>
</CsoundSynthesizer>
~~~

Assign `Cork.csd` to a fresh `CsoundUnity` with an AudioSource and an Audio Listener in the scene. The score plays twice, one second apart. Only cork reaches the output. Both hits share the same pitch, and the second uses four times the decay. Add `aWasher` to the mix to hear the striker as well.

`ImpactPair` creates a common pressure signal, `aDrive`. Each response takes that signal followed by pitch, decay, brightness, position, area and grain. The shared code handles mass, hardness and output level. Keep the signature and field order unchanged.

## 3. Optional registration in both workbenches

Make these changes in your own copy of the suite. Pick the next free ID (13 in this version). Save a backup first. Existing assets store integers, so append new entries and preserve all previous IDs.

1. Move `Cork.udo` to `Shared/UDOs/Materials`. Change its include to `../Core/Modal.udo`. Include `"Materials/Cork.udo"` next to Wood in `Impacts.udo`. Remove the local Cork include from the test CSD. In `MakeImpactBody` raise the material limit to 13 and add this branch after Water, before `endif`.

~~~csound
  elseif iM == 13 then
    iBody init CorkImpact, iP, iD, iB, iW, iH, iG, iL
~~~

2. In `Fractures.udo` raise the material limits in `FractureMaterialProfile`, `FractureRatios` and `FracturePieceImpact`. Add `elseif iM == 13 then` **before** the Water fallback in each of the first two selectors. Use `iP:FractureMaterial = WoodFractureProfile()` and `iR[] MatRatios 1` respectively. This defines a fallback for explicit fracture calls. The example keeps cork out of the breakable list.
3. In `MaterialImpacts.csd` and `BreakingObjects.csd` append **A   Cork** and **B   Cork** to the corresponding material combo boxes. Raise the upper limit to 13 on the material reads for `iMatA`, `iMatB` and `iMat` wherever present. Leave channel numbers, random ranges and gain limits alone.
4. In `ImpactBodyAsset.cs` append `Cork = 13` to `ImpactPairMaterial`, raise the maximum in `FromCsoundPreset` and exclude Cork in `IsMaterialBreakableByDefault`. Update the material tooltip. `ImpactPairPresetId` is a separate list of ready-made objects. This asset does not need a template. The CSD **All Materials** audition uses its own template pairs. Only extend that loop if you also add a template, both pair entries and the corresponding C# template mapping.
5. Append **Cork** to `FilterNames` in `MaterialImpactsDemo` and `BreakingObjects`. The first seven buttons include **All**. Replace the second row's hard-coded count of 7 with `FilterNames.Length - 7` in both panels. Leave `ObjectFilterIds` unchanged for this surface-only model. A breakable family would also need filter index 14 (material ID plus one).
6. Refresh the CSD and its includes in Unity, change the asset's Material to **Cork**, then repeat the listening test. Check both A and B, a 3D collision, and Cork as the landing surface in Breaking Objects. Verify an existing Water asset still selects Water. If you hear a splash, look for a material ID still clamped to 12.
