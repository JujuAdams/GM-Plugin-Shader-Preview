# Shader Preview | Game Maker Plugin

A GameMaker IDE plugin that compiles and previews GLSL shaders directly inside
the shader inspector. Select a shader resource and the inspector shows a live,
interactive preview with an editor for every shader uniform.

---

## 1. What It Does

When you select a shader resource, the inspector gains a "Preview" section:

- a **live preview panel** that renders the shader every frame:

  ![panel](.github/assets/preview_1.png)


- a **uniform inspector** below it with an editor for each uniform the shader
  declares (and for the built-ins the shader actually uses):
  
  ![uniforms](.github/assets/preview_2.png)

> ⚠️ **Status and testing.** The plugin is still in development. It has only
> been tested on **Windows** with **GameMaker LTS 2026**. Other operating
> systems and GameMaker versions may not work correctly.

---

## 2. Features

### 2.1. Live, Interactive Preview

- The shader recompiles automatically whenever the project is saved, so editing
  the shader and saving updates every open preview.
- The preview renders at the panel's native resolution and keeps the aspect
  ratio of the assigned `gm_BaseTexture` sprite, matching how GameMaker runs the
  shader on a sprite's surface.

### 2.2. Zoom and Pan

- **Mouse wheel** zooms in/out anchored at the cursor position.
- **Drag** pans the view; the pan is clamped so the frame never leaves the view.
- **Double-click** resets zoom and pan.
- **Pinch/magnify** gestures are supported for touchpads.

### 2.3. Uniform Inspector

Every parsed uniform gets a labelled editor row, chosen by the uniform type:

| Uniform type                     | Editor                        |
| -------------------------------- | ----------------------------- |
| `float`                          | slider / numeric field        |
| `int`                            | numeric field                 |
| `bool`                           | checkbox                      |
| `vec2/3/4`, `ivec*`, `bvec*`     | vector editor                 |
| `vec3`/`vec4` (colour-named)     | colour picker                 |
| `sampler2D`, `samplerCube`       | texture/asset picker          |

The value change is pushed to the renderer immediately and the preview updates
in real time. Colour-hinted uniforms (any name containing `color`, `colour`,
`tint`, or ending in `rgb`/`rgba`) are edited with a colour picker instead of
plain number fields.

### 2.4. Sampler Assignment

You can assign a sprite or other texture resource to any sampler in the shader.
`gm_BaseTexture` is exposed automatically whenever the shader references it, and
its assigned sprite drives the preview's aspect ratio. The texture is uploaded
as raw RGBA to the offscreen context, preserving alpha.

### 2.5. Built-In Parameters

`v_vColour` is exposed as an editable colour whenever the shader uses it. It is
not a uniform, so the renderer maps it onto the preview quad's vertex attributes
instead of setting a GL uniform.

### 2.6. Value Persistence

Edited uniform values are remembered per shader for the whole IDE session, so
they survive shader recompiles and preview gadget rebuilds.

---

## 3. How It Works

```
ShaderPreview/
├── ShaderPreview.cs             # IPlugin entry point (hooks IDE.OnProjectSaved)
├── ShaderPreview.gmplugin       # plugin manifest template (signed at build)
├── inspector/
│   ├── ShaderPreviewAssetExt.cs # registers the preview gadget for GMShader
│   ├── ShaderPreviewGadget.cs   # hosts preview + uniform panel, applies values
│   ├── ShaderPreviewPanel.cs    # preview widget (render loop, zoom/pan, samplers)
│   ├── UniformInspectorPanel.cs # scrollable list of uniform editors
│   ├── UniformValueStore.cs     # session-wide uniform value persistence
│   └── widgets/                 # per-type editor widgets + factory
├── renderers/
│   ├── GameMakerShaderParser.cs  # extracts uniforms/samplers + annotations
│   ├── ShaderSourceTranslator.cs # GM GLSL 120 -> desktop GLSL 330 core
│   ├── IShaderRender.cs          # renderer contract
│   └── GL/
│       ├── OffscreenGLContext.cs # hidden SDL2 OpenGL 3.3 context
│       ├── OpenGLShaderRender.cs # compiles, renders to FBO, reads pixels back
│       ├── ShaderProgram.cs      # program + uniform location/type handling
│       └── OpenGL.cs             # P/Invoke bindings for the needed GL functions
```

---

## 4. `@inspector` Annotations

Put a `/// @inspector slider ...` comment on the line before a uniform
declaration to constrain its editor:

```glsl
/// @inspector slider min=0.0 max=1.0 step=0.01
uniform float u_amount;

/// @inspector slider min=-100.0 max=100.0 step=1.0
uniform vec3 u_offset;
```

Recognised keys: `min`, `max`, `step`. A default value can also be given
directly in the declaration (`uniform float u_a = 0.5;`); it seeds the editor
until the user edits the value.