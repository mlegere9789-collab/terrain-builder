<!-- Fragment of lane AN for docs/RENDER.md. -->

Changes:

* "Pipeline", "Sky": add "Drawn clouds also dim the direct light of the sun on surfaces; a star field shows at night."
* "Picture effects", "Limits": replace "Clouds do not shade the ground or dim the sunlight, do not move in an animation and are drawn as one flat layer." with "Clouds do not move in an animation and are drawn as one flat layer; their shadows dim only the direct light, not the sky light."
* Add the section below after "Picture effects".

## Glass in the sun, cloud shadows and stars

**Glass.** The ray from a surface to the sun (or moon) crosses thin panes and smooth solid glass (roughness below 0.03). It goes in a straight line; each face takes away its Fresnel reflection and multiplies by the base colour (a thin sheet counts both reflections at once). There is no bending and no absorption inside the body, so thickness makes no difference, and no caustics: a lens or a sphere gives an even, dimmed light. A bounced path that leaves through clear solid glass does not add the sun a second time. **Rough solid glass still blocks the direct sun.** The Rhino commands and the material library make only thin glass, so their pictures do not change; solid glass comes only from a scene built through the library with `Thin = false`.

**Cloud shadows.** Only with drawn clouds (`--clouds`, `Clouds`) above 0. The noise that draws the sky is also read on a flat layer 1500 m above z = 0, along the ray to the sun; a full cloud takes away 90 percent of the direct light, and the sky light is unchanged. Seen from the scene origin the shadows agree with the clouds drawn around the sun. The patches are hundreds of metres wide, so a small model can be wholly lit or wholly shaded; another seed gives another pattern. The sun disc seen in a mirror is still hidden by the cloud as drawn in that direction. Exposure does not take the shadows into account.

**Stars.** A decorative field, the same in every picture: fixed in scene coordinates, not a star catalogue, and it does not turn through the night. None until the sun is 6 degrees below the horizon, full from 12 degrees; cloud cover dims them (none when overcast) and drawn clouds hide them. With `--moon`, the sun's real height decides, and a moon above the horizon dims the stars by up to 80 percent at full moon. The stars are seen by the camera and in mirrors and through glass that the camera looks through; they do not light the scene. **This changes night pictures made with the default settings**; day and dusk pictures are unchanged. Nothing here was run in Rhino or on Windows.
