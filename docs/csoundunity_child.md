## CsoundUnityChild ##

New in version 3.0, the CsoundUnityChild component lets you read the AudioChannels found in a CsoundUnity instance. You can have as many audio channels you want in your Csd.  
You can set them with the *chnset* opcode.  
See the example below:
```csound
;csd file
<Cabbage>
form caption("Test CsoundUnityChild") 
rslider channel("gain"), range(0, 1, .4, 1, .01), text("Gain")
rslider range(0, 1, 1, 1, 0.001), channel("hrm1")
rslider range(0, 1, 0, 1, 0.001), channel("hrm2")
rslider range(0, 1, 0, 1, 0.001), channel("hrm3")
rslider range(0, 1, 0, 1, 0.001), channel("hrm4")
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-n -d 
</CsOptions>
<CsInstruments>
; Initialize the global variables. 
ksmps = 32
nchnls = 2
0dbfs = 1

giWave1 ftgen 1, 0, 4096, 10, 1
giWave2 ftgen 1, 0, 4096, 10, 1, .5, .25, .17

;this instrument sends audio to two named channels
;this audio can be picked up by any CsoundUnityChild component..
instr ChildSounds
    a1 oscili 1, 440, giWave1
    chnset a1, "sound1"
    a2 oscili 1, 840, giWave1
    chnset a2, "sound2"
endin

</CsInstruments>
<CsScore>
;causes Csound to run for about 7000 years...
f0 z
i"ChildSounds" 0 z
</CsScore>
</CsoundSynthesizer>
```

To be able to pick those named channels, create a GameObject and add the CsoundUnityChild component. An AudioSource will be added if there is none.  
There you can choose the AudioChannels that this CsoundUnityChild will play and in which configuration.  
If AudioChannelsSetting is set to MONO, the selected AudioChannel is one signal and reaches every output channel, at its own level, the way a mono orchestra does on the parent.  
If AudioChannelsSetting is set to STEREO, the two selected AudioChannels take the first two output channels, and the speakers past them stay silent. On a surround output, give the orchestra the channels you want to reach them.  
Both paths of this component follow that rule and come out at the same level, and when the AudioSource is spatialized the component is placed as one point source: every speaker receives its channels summed, scaled by the gain Unity's panner computed. See [Audio Output Path](audio_output_path.md#channels-and-speakers).

<img src="images/setupCsoundUnityChild.gif" alt="CsoundUnityChild" width="900" height="926"/>

### Channels registered at runtime

The CSD parser recognises literal names in `chnset`. When an instrument computes the name, register the resulting string from C#. In this example the first channel is `audioChannel_01`.

```csound
;csd file
instr 1
kEnv madsr .1, .2, .6, .4
aOut vco2 p5, p4
inumber = 1
Sname sprintf "audioChannel_%02d", inumber
chnset aOut, Sname 
outs aOut*kEnv, aOut*kEnv
endin
```

Once the parent has initialised, register and select the channel on the main thread. Both calls can run in the same frame.

```csharp
var child = gameObject.AddComponent<CsoundUnityChild>();
child.Init(csoundUnity);
csoundUnity.AddAudioChannel("audioChannel_01");
child.SetAudioChannel(0, "audioChannel_01");
```

For stereo, use `child.Init(csoundUnity, CsoundUnityChild.AudioChannels.STEREO)` and select a name for each output slot, 0 for left and 1 for right. A slot can also be bound before registration. It stays silent until the parent publishes audio for that name.

Call `csoundUnity.RemoveAudioChannel("audioChannel_01")` when you no longer need the channel. The audio thread applies the change at its next update. Other slots keep their signals. Registering the same name again reconnects any children and readers still following it. Removal stops Unity collecting the channel and leaves the Csound instrument running.

For frequent triggers, register a fixed set of names once and reuse them. Registering new channels allocates working buffers.

### Selecting channels by index

`csoundUnity.availableAudioChannels` reflects additions and removals immediately. Treat it as a read-only snapshot and fetch it again after changing the list. `SetAudioChannel(int channel, int audioChannel)` resolves the current index to a name. The selection follows that name when indices shift, just like a selection made in the Inspector.

```csharp
// C# code  
  
[Tooltip("The radius of the circle where the children will be placed, starting from the position of this GameObject")]
[SerializeField] private float _radius = 200f;
[Tooltip("How many meters more the sources will be audible from. This value will be summed to the radius. " +
  "It is to make sure that there will be some sound when the player is equidistant from the sources")]
[SerializeField] private float _rollofTolerance = 100f;
[Tooltip("The CsoundUnity children prefab")]
[SerializeField] private GameObject _childPrefab;

private CsoundUnity _csound;

IEnumerator Start()
{
    _csound = GetComponent<CsoundUnity>();
    while (!_csound.IsInitialized)
        yield return null;

    var n = _csound.availableAudioChannels.Count;

    for (var i = 0; i < n; i++)
    {
        var angle = i * Mathf.PI * 2 / n;
        var pos = new Vector3(Mathf.Cos(angle), 0,  Mathf.Sin(angle)) * _radius;
        var go = Instantiate(_childPrefab, this.transform);

        go.transform.position = pos;
        var child = go.AddComponent<CsoundUnityChild>();
        child.Init(_csound, CsoundUnityChild.AudioChannels.MONO);
        child.SetAudioChannel(0, i);
        child.name = _csound.availableAudioChannels[i];
        var aS = go.GetComponent<AudioSource>();
        aS.rolloffMode = AudioRolloffMode.Custom;
        // when the audio listener is 'radius' meters far from the audio source, there will be no sound, 
        // since the rolloff function will lower the volume accordingly to the custom curve, and at maxDistance the volume will be 0. 
        // Let's add 'rollofTolerance' meters more to have some sound when the listener is equidistant from the created sources
        aS.maxDistance = _radius + _rollofTolerance;
    }
}
```

### Pooling children onto moving objects

A child is bound to an audio channel, and that binding survives a reparent: the component keeps
reading the same channel wherever its GameObject ends up. A fixed pool follows from this. Create
once as many children as the orchestra has dry channels, then move the one you lease onto whatever
should be heard, start a note that writes into its channel, and leave it there until the tail has
finished.

The budget belongs to the orchestra, not to the scene: a csd writing `impact_1` to `impact_16` can
sound in sixteen places at once, and the seventeenth caller has to be told something. Dropping the
new voice is usually better than cutting a ringing one, because the cut is heard and the absence
often is not.

**Spell Forge 3D** in [Procedural Sound Effects](samples.md) runs five pools across four shared
instances. Its 56 children move between actors and projectiles. Each new actor draws on the same
pool, so check the in-game counters if a sound is missing.

Unity has a budget of its own, and a pool spends it all at once. A child plays a carrier clip that
never stops, so it holds one of Unity's real voices for as long as it exists, silent channel or not,
and so does every instance. **Project Settings > Audio > Max Real Voices** defaults to **32**. Above
that limit Unity virtualises the least audible sources, and a virtualised source stops running its
audio callbacks: whatever the orchestra writes into its channel is not heard. Count one voice per
instance and one per child, then raise the limit before the scene needs it.

### Doppler does nothing here

A child reads an audio channel its parent published and writes it into the buffer in the filter
callback, so Unity has no clip to resample and `dopplerLevel` is idle: measured, four children held
330.00 Hz while a plain AudioSource beside them swept from 213 to 446. Everything else Unity does
with position arrives as usual, distance attenuation and panning included.

A shift for a child is made in the parent's orchestra, and once per child, since they each sit
somewhere else: see [Doppler](doppler.md).
