# Material Impacts

Strike several objects with one CsoundUnity component. The sounds are synthesised at playback and their resonances can overlap.

Open **MaterialImpacts.unity** and enter Play Mode. Select one of the 16 object presets, then press **Hit** or Space to strike it at its preset contact point. H hides the panel. Edit **Strike position** in the Inspector to change the contact point.

Compare **Small Bottle**, **Glass Bottle** and **Large Bottle** for changes in size and decay, or switch between **Small Crate**, **Wooden Crate** and **Thick Crate**. **Ceramic Jar** and **Ceramic Tile** use a separate modal profile with paired modes. **Crate + Glass** combines a low wooden body with higher glass modes.

The four macros are available in the Game view and the Inspector and are stored with each preset.

| Macro | Audition |
| --- | --- |
| Object size | Larger bodies pitch lower. |
| Thickness | Changes body pitch and the weight of the contact. |
| Ring time | Sets the nominal low-mode decay after a strike. |
| Strike angle | Moves between a square impact and a glancing blow and changes the pitch, contact and ring. |

`MaterialsDemo.Strike(force, position)` and `SetMaterial(index)` operate on the selected object. Force and position are normalised. The material index follows the zero-based Inspector order. In a MIDI-capable Csound host, note-on events strike the current body with velocity-scaled force.

A strike sends a weighted impulse into the object's modal voice. The final mix has a soft ceiling after per-object gain.

MIT. See [LICENSE.md](LICENSE.md).
