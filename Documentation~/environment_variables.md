## Environment Variables

New in **CsoundUnity** 3.2.0, it is now possible to set the **Csound** *Environment Variables* independently for each **CsoundUnity** instance in your scene.  
You can use the *Environment Variables* to set the directories where **Csound** will look for specific files.  
Those files include *audio* files (in any format supported by **Csound**), *sound font* files, *hrtf* files, but also plugins and other formats.  
See the [Csound Environment Variables Page](https://csound.com/docs/manual/CommandEnvironment.html) from the **Csound** manual for more information.

> For an overview of all the ways to load external files into Csound — including this one, plus the AudioClip-based mechanisms — see [Loading external files](loading_external_files.md).  

You can add as many Environment Variables as you want. Be aware that a duplicated setting (same Platform and same Type) will cause the second setting in the list to be picked.  

In the following image, we are setting the *SFDIR* folder for all the supported platforms to the *Application.PersistentDataPath*, inside a *CsoundFiles* folder:
 
<img src="images/sfdir.png" alt="Csound Global Environment Folders" width="900" height="627"/>

Those Environment variables will be set **BEFORE** the **CsoundUnity** instance starts.
Be sure to copy the needed files in a directory where **CsoundUnity** will have access to.  
For example, on the **Android** platform, remember that the *StreamingAssets* folder must be accessed with a *WebRequest*, and this is not done automatically by **CsoundUnity**, so **Csound** won't find the files placed there, also if you set the folder correctly.  
Instead, on the **Android** platform, **you should always place your files in the** ***Application.persistentDataPath*** **folder**.
When you use the *persistentDataPath* folder, you will need a way to copy the files there.  
Look at the **Environment** samples (see [Samples](samples.md)) in the **CsoundUnity** package for how to do it.

On desktop and iOS/visionOS you can safely use the *StreamingAssets* folder directly (on **WebGL**, files must be preloaded into Csound's virtual filesystem — see [WebGL support](webgl_support.md#read-files)).

You can preview the paths that will be used at runtime for each platform selecting the "Runtime paths" toggle. This setting won't have any active effect, but this info can be helpful during development.  
When this toggle is not selected you will be able to open the folder related to your development platform just by clicking the shown path.  
The environment settings have copy-paste support.

### CopyFilesToPersistentDataPath

The `CopyFilesToPersistentDataPath` component (found in the package under `Runtime/Utilities/Components/`) automates copying files into `Application.persistentDataPath` before CsoundUnity starts — the most reliable way to make files available to Csound via Environment Variables on any platform, including Android.

**Supported file types:**

| Type | Source | Notes |
|---|---|---|
| Audio files | `Resources` folder as `AudioClip` | wav, aif and any format supported by Csound |
| Sound fonts | `Resources` folder as `TextAsset` | Rename `.sf2` → `.bytes` so Unity imports it |
| Csound plugins | `Resources` folder as `TextAsset` | Desktop only (dylib / dll renamed to `.bytes`). On Android / iOS plugins must be bundled at build time |
| Additional binary files | `Resources` folder as `TextAsset` | Wavetables, IRs, or any data Csound reads from disk (`.bytes` / `.txt`) |
| StreamingAssets files | `StreamingAssets` folder | On Android read via `UnityWebRequest`; on other platforms copied directly |

**Setup:**

1. Keep the CsoundUnity GameObjects **inactive** when entering Play Mode
2. Add `CopyFilesToPersistentDataPath` to a GameObject that is **active** on startup
3. Assign the files to copy and the CsoundUnity instances to activate when done
4. Set the matching Environment Variable (e.g. `SFDIR`) on each CsoundUnity instance to `Application.persistentDataPath`

<img src="images/copyFiles.png" alt="The Copy Files To Persistent Data Path inspector" width="600" height="428"/>

`IsCopying` is true while a copy is running. When it becomes false, `copyCompleted` reports success
and `FailedFileCount` reports how many files failed. A failed copy logs the affected files and leaves
the listed CsoundUnity objects inactive. Existing destination files count as available. Calls to
`Copy()` during an operation are ignored; calling it after completion starts a fresh operation and
clears the previous errors. Disabling the copier cancels an unfinished operation. URI-based
StreamingAssets requests have a 30-second timeout.

See the `Environment/SFDIR` and `Environment/Load Plugins` samples for complete working examples.
`SFDIR.unity` demonstrates activation after copying. `SFDIR_Alternative.unity` keeps its Csound
object active with **Initialize On Awake** disabled and calls `Initialize()` after copying succeeds.
`SFDIR_Prefab.unity` instantiates the prefab after copying, then initializes it explicitly.
The latter two scenes and **Load Plugins** share `EnvironmentSampleInitializer`: it waits for
`IsCopying` to become false, checks `copyCompleted`, subscribes to `OnCsoundInitialized` and calls
`Initialize()`. Its `Instance` property exposes the target, and `IsReady` reports successful
initialization with a compiled orchestra. Their copy components have an empty activation list and
**Auto Start** disabled, so the initializer controls the sequence.

### Loading Csound plugins

**By default no plugin is loaded at all.** On the editor and on desktop, CsoundUnity points Csound's
plugin search at a folder that holds none. Without that, Csound would look where its own installer
puts them, and a machine with Csound installed system wide would feed those plugins to the library
shipped here: when the two are different versions, that combination crashes. The editor, or a
build on the machine of whoever happens to have Csound installed.

Setting *OPCODE7DIR64* is what turns plugin loading back on, and the folder you name is used instead
of the empty one. The inspector's channel scan follows the same setting, so a csd that needs a
plugin opcode, say `oscinit` and `osclisten` which live in `libosc`, is parsed the same way it
will run. Csound 7 also supports `CS_USER_PLUGINDIR` (for user plugin opcodes kept separate from
the package directory) and `CS_UDO_DIR` (for `.udo` User Defined Opcode files included by name).
For `#include` directives inside `<CsInstruments>`, CsoundUnity also resolves and embeds included
files automatically at edit time: see [Loading external files](loading_external_files.md#include-files-in-csinstruments).

The package ships no plugin of its own, so the folder you point at is yours to fill. Mind that a
plugin may need a library next to it: `libosc` loads `liblo`, and looks for it along the path it was
built with.

For desktop applications you can safely use the *OPCODE7DIR64* folder setting to load plugins, placing **Csound** plugins basically anywhere the editor/built application can find them.
Be sure to copy the plugins there before **CsoundUnity** starts.

On the **Android** platform this setting will not work, because native libraries are meant to be placed in a "lib" folder (aka [**Android NativeLibraryDir**](https://developer.android.com/reference/android/content/pm/ApplicationInfo#nativeLibraryDir)) in the built apk to be loaded.  
When building for **Android**, **Unity** copies its libraries and all the plugins found in the project that have been set for the **Android** target platform (and the selected CPU) in that *lib* folder inside the apk.

To be able to use **Csound** plugins on **Android**, from version 3.4.0 a special base folder has been added to the Environment settings, called *Plugins*.

If this is set, once the app is built it will try to load **Csound** plugins from the **Android NativeLibraryDir**.  

For this to work simply copy the **Csound Android** plugins you wish to use anywhere in the **Unity** project, but be sure to set the right platform for them:  

<img src="images/android_plugin.png" alt="Android Plugin Settings" width="600" height="717"/>

Add the plugins for each CPU you want to support.  

Also be sure to set the *OPCODE7DIR64* to *Plugins*, so that CsoundUnity will try to load them.
The Suffix folder will be ignored.
  
You can still set the *SFDIR* in another location to load sound files or any additional files, like in the example below:  
<img src="images/plugin_settings.png" alt="Environment settings for Android" width="900" height="473"/>
