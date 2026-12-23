# Lociscope

A small Windows program that reads FISH pictures. It finds the fluorescent signals, counts them in every nucleus, adds up the nuclei of a whole slide and compares them with your normal controls.

![A grey plant cell nucleus with an outline, labelled 2R2G. Two red and four green FISH signals are ringed and numbered. Three of the green ones lie in a row.](docs/signals.png)

*A nucleus of sugar beet (Beta vulgaris) with probes for 5S rDNA (red, Cy3) and 18S-5.8S-25S rDNA (green, FITC), after Lociscope marked it. The three green spots in a row are one signal that has come apart, so they count once, and the pattern is 2R2G. That matches the count by eye: two red and two green signals. Picture: Biomathica.*

## Why

One nucleus says little in interphase FISH. Probes fail, signals lie on top of each other, and nuclei overlap, so people sit at the microscope and count 100 to 300 nuclei by eye, then work out whether an unusual pattern is more common than in normal cells. Lociscope does the first count, shows you every decision so that you can correct it, and does the sums.

- **Nuclei:** takes touching nuclei apart and gives each one its pattern, such as 2R2G for two red and two green signals. Nuclei that are cut off, overlap or have an unusual shape are left out, with the reason. You can overrule it.
- **Split signals:** two spots of one dye less than one signal width apart count as one.
- **Probe types:** simple counting, fusion probes and break-apart probes.
- **Many pictures:** adds up a whole slide, and works out a cutoff for each pattern from your own normal controls.
- **Dyes:** separates the DNA stain (such as DAPI), green, red, magenta and cyan, and suggests a dye for each. You confirm it.
- **Brightness:** the average, peak and total above the background around each signal. Overexposed signals are marked.
- **Place:** which nucleus or object a signal is on, and how far along a straight chromosome, or how deep inside a nucleus. For RNA probes: inside or outside the nucleus.
- **Overlaps:** signals of two dyes in the same spot.
- **Export:** CSV tables and the marked picture.

It works without internet and sends your pictures nowhere.

![The Lociscope window with the same picture, the list of signals, the dyes and the result](docs/window.png)

This picture is in the program: press **Try the example** at the top.

## What a picture cannot tell

- **Whether a missing signal is really missing.** It can lie above or below the focus, or behind another one. That is why patterns are compared with normal controls.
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
2. Check what the picture shows, the probe type, and each dye name against your protocol. Untick a colour that has no probe.
3. Look at each ring and each outline. Untick what is wrong, and double-click a signal that was missed.
4. Save the table and the marked picture.

Drag a box to leave out letters, arrows and scale bars, because they are counted too.

### Count a whole slide

1. Set up the dyes on one picture as above.
2. Press **Count many pictures**, then **Add sample pictures**. All of them are read with the same settings. Files that differ only in a dye or channel name, such as `s1_DAPI.tif` and `s1_FITC.tif`, are put together.
3. Double-click a picture in the list to check it. After correcting it, press **Add the open picture** to use your corrections.
4. **Add normal controls** made with the same probe and the same kind of sample. Each pattern then gets a cutoff.

The cutoff is the largest number of nuclei still expected by chance, one-sided at 95%, from the binomial distribution. It is the same as `CRITBINOM(nuclei, share in controls, 0.95)` in a spreadsheet, as recommended by [Ciolino, Tang and Bryant (2009)](https://pmc.ncbi.nlm.nih.gov/articles/PMC2710710/). A pattern that no control has is treated as if one control nucleus had it. Few controls give a poor cutoff, and the program says so.

### Pictures it opens

PNG, JPEG, BMP, GIF, and 8 or 16-bit TIFF (plain, LZW or Deflate), including TIFFs with several channels from ImageJ and OME. Not yet: microscope maker formats such as CZI, LIF and ND2, and depth stacks. Save those as TIFF in [ImageJ/Fiji](https://fiji.sc) first.

## How it works

The DNA stain is separated from the background with Otsu's threshold. Touching nuclei are parted where the shape has a waist, and gaps in the patchy stain of a large nucleus are closed. For each dye, the wide background is taken off, and a signal is a spot that stands out clearly from the noise. "Find faint" sets how clearly. Position along a chromosome is measured on its long axis, so it is given only for straight, separate ones.

The tests use the picture above, a published picture of human cells, and simple drawings where every position and brightness is known.

### How well it works

Measured on 50 fluorescence pictures of nuclei outlined by experts, which were not used to tune it (from [BBBC038](https://bbbc.broadinstitute.org/BBBC038), [Caicedo et al. 2019](https://doi.org/10.1038/s41592-019-0612-7), CC0):

| | Version 0.1.1 | Version 0.3.0 |
| --- | --- | --- |
| Nuclei found, of 2,460 | 968 | 1,803 |
| Of the nuclei it chose to count, outlined correctly | not available | 1,067 of 1,122 (95%) |

A nucleus counts as found when more than half of the joint area is shared with the expert's outline.

Those pictures have no FISH signals. So signals were added by computer to 25 of them, with a known number in each nucleus. The pattern was right in 590 of 658 counted nuclei (90%) when signals of one dye lay clearly apart, and in 501 of 658 (76%) when they were placed at random, because some then lay on top of each other. **This is a simulation. It has not yet been compared with people counting real FISH slides.**

**Automatic counts on real pictures can be wrong**, mostly in crowded or hazy ones, so always check the rings.

## Build it

On Windows, double-click `build.bat`. It uses the C# compiler that is part of .NET Framework 4, so nothing else is needed. The program appears in `out\`.

`ci.ps1` is what GitHub runs: it builds against the .NET 4.0 libraries and runs the tests in `tests\`.

## Contact us

contact@biomathica.com

## Licence

Apache License 2.0. Made by Biomathica. Dye wavelengths come from [FPbase](https://www.fpbase.org). One test picture has its own licence: [Hsu et al. 2013](https://doi.org/10.3390/ijms14010057), CC BY 3.0, see [NOTICE](NOTICE).
