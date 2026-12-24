# imgcat: `cat` for images

Prints images in the terminal, or shows them in a viewer beside your shell. Real pixels (sixel) where the terminal has that,
such as Windows Terminal 1.22 and later, WezTerm or foot; coloured half blocks elsewhere.

```bash
dnx SharpAstro.Imgcat photo.jpg                  # run it once (.NET 10 SDK); in Git Bash: dotnet tool exec SharpAstro.Imgcat
dotnet tool install --global SharpAstro.Imgcat   # or install it (.NET 10 runtime)

imgcat photo.jpg                     # print it here
imgcat --view a.png b.png            # look at them here, full window
imgcat --pane a.png b.png            # look at them in a Windows Terminal split
```

It reads PNG, JPEG, TIFF, WebP, HEIF, GIF (the first frame), BMP, TGA, JPEG XL, JPEG 2000, JPEG XR, OpenEXR, Radiance HDR and
Netpbm, by [SharpAstro.Codecs](https://github.com/SharpAstro/Codecs).

## The viewer

| Key | |
|---|---|
| `n`, Page Down, space, Alt + wheel down | next image |
| `p`, Page Up, backspace, Alt + wheel up | previous image |
| `f` | fit |
| `1` | one to one |
| `+`, `-`, wheel | zoom, with the wheel about the pointer |
| arrows, drag | move |
| `q`, Esc | close |

Images of the same size keep the zoom and the place when you flip between them, so two versions can be compared at one spot. A
file that is written again is shown again. Shift + wheel flips too, where the terminal passes it on; Windows Terminal does not.

## `--pane`

The first call splits the Windows Terminal window used last and gives the keyboard back to the pane you were in. A later call from
the same pane hands its images to the viewer that is open. `--window <name>` splits another window, `--size 0.3` sets the
split's share of the width, and `--channel <name>` names the viewer, for two shells that share one.

For programs that show images while you may be somewhere else:

| | |
|---|---|
| `--pane --if-front <image>...` | splits only while this tab is in front, where the split would land; else opens no split and exits with 3 |
| `--pane --if-focused <file> <image>...` | splits only while the file says `focused`, read right before the split; else as `--if-front`. For a program that knows whether its pane has the keyboard |
| `--add <image>...` | adds to the open viewer, which stays at the image it shows; exits with 4 when none is open |
| `--front` | exits with 0 when this tab is in front, else with 3 |
| `--close` | closes this pane's viewer; exits with 4 when none is open |
| `--ring` | rings this pane's bell, which marks its tab |

Every `--pane` replaces the list of images, so after an exit code of 3 pass those images again, with any new ones.

## Colours

A sixel image has at most 256 colours, at 101 levels a channel. imgcat sends a picture as one image for each row of cells, each
with the 255 colours that suit it best, and spreads what is left over between neighbouring pixels. That is thousands of colours
in a picture, close to true colour. Windows Terminal counts a cell as 10 by 20 pixels whatever the font, so a smaller font
shows more detail.
