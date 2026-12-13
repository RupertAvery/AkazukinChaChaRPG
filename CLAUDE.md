This is a project for translating and patching the SNES game Akazukin Chacha RPG

`src` - contains the ca65 ASM code for generating the patch
`tables` - contains the TBL files for mapping hex codes to known characters
`res` - contains resources used to generate the font bitmap used in the translated patched 
`tools` - contains the Python tools: script extraction and checking, translation insertion, font conversion, and tile/palette/map extraction
`AkazukinChaChaExplorer` - WPF explorer and translation editor; saves the translation JSON that `tools/insert_translation.py` builds the ROM from