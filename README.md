# ShaderServant
A lightweight, high performance alternative to NPRShader. This point is to provide a simple and non-intrusive external shader loader while also supporting the old NPR standard. To clarify, this means NPR materials work **perfectly fine without any edits**.

Global plugin support for all plugins that use standard game functions to read materials!

# Installation
1. Throw the folders within the packaged archive into your root game folder. <sub>Psst! this is the same folder where COM3D2.exe can be found!</sub>
2. From [COM3D2.Serialization](https://github.com/luvoid/CM3D2.Serialization) grab and place the .dll from the releases into Bepinex/Plugins
3. Go.

**YOU MUST REMOVE NPRSHADER.**

Requires:
- BepinEx
- COM3D2.Serialization
- Game Version: COM3D2 2.34+ (2.x). For COM3D2 2.5 / 3.x, use the build from the `master` branch.

# Adding New Shaders
Simply create an asset bundle that contains a default material and the shader it's using and ShaderServant will dynamically load and use it when a mate file asks for it. If you have a shader pack and would like it to be included with ShaderServant, feel free to raise an issue and include your file.

# NPRShader Material Support
ShaderServant works perfectly fine with NPR materials. Again, you do **not** need to change your materials at all if they worked with NPRShader. The below edits open up custom functionality not available in NPRShader, unique to ShaderServant.

# Advanced Mates
This plugin seeks to be a simple and flexible external shader loader. So apart from loading all of NPRShader's shaders, it also can load any shader packages placed into ShaderServantPacks.
However, in doing this, we saw there was a need for a more efficient and flexible way of toggling keywords and setting cubemaps. This is our advanced mates format that only works with ShaderServant.

If you wish to use advanced material functions, keep reading. Also, you're gonna need updated tools to handle the cube texture type: [Updated English Tools](https://www.mediafire.com/file/r2hqhlggi10ev5i/%255BCOM3D2%255DEnglish_Mod_Tools_Pack_3.28.2020.zip/file)

## Remove `_NPRMAT_` from file name!
NPR material files are denoted by using `_NPRMAT_SomeShaderName` in order to load shaders. However, when SS(ShaderServant) detects `_NPRMAT_` it will internally convert it to an advanced material but if you mix the keyword with advanced material functions, it will produce errors. Your advanced materials should be named just like your typical materials. Whatever you want, just no `_NPRMAT_`

![image](https://github.com/krypto5863/COM3D2.ShaderServant/assets/29824718/b2478521-f7cc-4812-8d1b-7cfdbbb8f744)

## Set Shaders
NPR used the shader fields within the mate files as a fallback and relied on the file naming convention to fetch the shader it wanted. But this creates undue complexity for little return. We instead use old reliable and fetch the shaders the old fashioned way. Here is an example of the values you might put into shader fields.

![image](https://github.com/krypto5863/COM3D2.ShaderServant/assets/29824718/7cf17cd6-8c69-4d1e-a305-f86968bd7047)
![image](https://github.com/krypto5863/COM3D2.ShaderServant/assets/29824718/d78654f7-6363-4a64-b354-199d1e7e8df7)

### Where can I find shader name and material names?
On startup, SS will log all shader names and their materials to a text file in `ShaderServantPacks\ShaderReport.txt`:
![notepad_lkUY3gKQud](https://github.com/krypto5863/COM3D2.ShaderServant/assets/29824718/742d116a-3b8f-4b6d-b566-ff72b4237fd6)

Alternatively, you can check inside of `bepinex/LogOutput.log` or the console itself for something as follows:
![notepad_0Kff90JlfN](https://github.com/krypto5863/COM3D2.ShaderServant/assets/29824718/788d8796-f432-4ecd-8a36-f86df63292fd)
### Material Template?
When modders add shaders into a shader package, they should include a "default" material that uses said shader. This material contains the values that will be used initially when the material is created. Afterwards, any changes defined in the mate files are set.

Obviously this means a modder can define the entire material in the package and use a barebones mate, or do the opposite and use a default material and a very long and complex mate. We suggest the former.

## Toggling Keywords
Add a new float property to your material file. The name of this property will be the Keyword with the SS toggle keyword added. For example:
- `_UseReflections_SSKEYWORD`
- `_InterpolateMatcaps_SSKEYWORD`
- `_PreferLeeches_SSKEYWORD`

Your float value itself should be 0 or 1:
- 1 keyword enabled. 
- 0 keyword disabled.

![image](https://github.com/krypto5863/COM3D2.ShaderServant/assets/29824718/95541f05-fcc6-4c7b-af0c-0837eb7f505b)

**May cause issues if you leave the `_NPRMAT_` keyword**

## Using Cubemaps
Cubemaps are special textures that need to be converted internally to cubemaps and then set to their appropriate property. There is no reliable way to detect when a property takes a cubemap, so SS needs to be told. There are two ways:
- Change the texture type from `tex2d` to `cube` in the mate file.
- Keep the texture as `tex2d` and use a property whose name contains `cubetex` (case-insensitive), like `_CubeTex`. This is how NPR materials do it, so they work as-is.

Supported image layouts are picked by the image's width to height ratio:
| Ratio | Layout | Face order |
|---|---|---|
| 6:1 | Horizontal strip | +X, -X, +Y, -Y, +Z, -Z (left to right) |
| 1:6 | Vertical strip | +X, -X, +Y, -Y, +Z, -Z (top to bottom) |
| 4:3 | Horizontal cross | +Y above +Z; middle row -X, +Z, +X, -Z; -Y below +Z |
| 3:4 | Vertical cross | +Y above +Z; middle row -X, +Z, +X; then -Y, then -Z below +Z |
| 2:1 | Panorama (equirectangular / lat-long) | Projected |
| 1:1 | Sphere map (mirror ball) | Projected |

Other ratios log a warning and the texture is skipped. Converted cubemaps are cached, so materials that share one load it only once.

![image](https://github.com/krypto5863/COM3D2.ShaderServant/assets/29824718/bf3529e3-28da-4527-8e64-04a261be151f)
