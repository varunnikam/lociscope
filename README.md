# Lociscope

A small Windows program that reads a FISH picture. It finds the fluorescent signals, measures how bright they are and tells you where they lie on the stained DNA.

![Human nuclei and chromosomes in blue. Three red and three green FISH signals are ringed and numbered.](docs/signals.png)

*Cells of a man, with probes for chromosome X (red, rhodamine) and Y (green, SpectrumGreen), after Lociscope marked them. It finds one X and one Y signal in each of the three cells, as the paper reports. Picture: [Hsu et al. 2013](https://doi.org/10.3390/ijms14010057), Figure 3A, [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/), cropped, with rings and numbers added.*

- **Dyes:** separates the DNA stain (such as DAPI), green, red, magenta and cyan, and suggests a dye for each. You confirm it.
- **Brightness:** the average, peak and total above the background around each signal. Overexposed signals are marked.
- **Place:** which object a signal is on, and how far along a straight chromosome, or how deep inside a nucleus. For RNA probes: inside or outside the nucleus.
- **Overlaps:** signals of two dyes in the same spot.
- **Export:** a CSV table and the marked picture.

It works without internet and sends your pictures nowhere.

![The Lociscope window with the same picture, the list of signals, the dyes and the result](docs/window.png)

This picture is in the program: press **Try the example** at the top.

## What a picture cannot tell

- **The exact dye.** FITC, Alexa Fluor 488 and GFP are all green. If your file names the dye, Lociscope uses that name. Otherwise it is a guess, and says so.
- **DNA or RNA.** A signal looks the same on both. It depends on your probe and protocol, so you choose it.
- **Which chromosome.** Object numbers only count what is in the picture. They are not karyotype numbers.
- **The position in the sequence.** A light microscope shows a region, not a base.
- **Brightness between pictures**, unless both had the same exposure and were saved without changes.

For research and teaching. Not for medical diagnosis.

## Get it

Download `Lociscope.exe` from the Releases page and run it. There is nothing to install.

The file is not code-signed, so Windows may warn that the publisher is unknown. Choose "More info", then "Run anyway".

It needs .NET Framework 4, which Windows 8, 8.1, 10 and 11 already have. Windows 7 and older may need [.NET Framework 4](https://dotnet.microsoft.com/en-us/download/dotnet-framework) installed first. It is built against the .NET 4.0 libraries, but has **not yet been tried on a real old computer**.

## Use it

1. **Open picture.** Or choose **More > Open separate files** if you have one TIFF for each dye. Those give better measurements than a coloured picture.
2. Drag a box around one cell. Leave out letters, arrows and scale bars, because they are counted too.
3. Check what the picture shows and what your probe binds to.
4. Check each dye name against your protocol.
5. Look at each ring, and untick anything that is not a real signal.
6. Save the table and the marked picture.

### Pictures it opens

PNG, JPEG, BMP, GIF, and 8 or 16-bit TIFF (plain, LZW or Deflate), including TIFFs with several channels from ImageJ and OME. Not yet: microscope maker formats such as CZI, LIF and ND2, and depth stacks. Save those as TIFF in [ImageJ/Fiji](https://fiji.sc) first.

## How it works

The DNA stain is separated from the background with Otsu's threshold. For each dye, the wide background is taken off, and a signal is a spot that stands out clearly from the noise. "Find faint" sets how clearly. Position along a chromosome is measured on its long axis, so it is given only for straight, separate ones.

The tests use the published picture above, and simple drawings where every position and brightness is known. **Automatic counts on real pictures can be wrong**, mostly in crowded or hazy ones, so always check the rings.

## Build it

On Windows, double-click `build.bat`. It uses the C# compiler that is part of .NET Framework 4, so nothing else is needed. The program appears in `out\`.

`ci.ps1` is what GitHub runs: it builds against the .NET 4.0 libraries and runs the tests in `tests\`.

## Contact us

contact@biomathica.com

## Licence

Apache License 2.0. Made by Biomathica. Dye wavelengths come from [FPbase](https://www.fpbase.org). The example picture has its own licence: Hsu et al. 2013, CC BY 3.0, see [NOTICE](NOTICE).
