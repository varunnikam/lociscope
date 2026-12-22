using System;
using System.Collections.Generic;

namespace Lociscope
{
    /// <summary>Dyes used in FISH. Peak wavelengths come from FPbase (https://www.fpbase.org), read on 23 December 2026.
    /// 0 means that FPbase does not list the dye, so no number is shown.</summary>
    public class Dye
    {
        public readonly string Name, Colour;
        public readonly int Excitation, Emission;
        public readonly bool StainsDna;

        private Dye(string name, string colour, int excitation, int emission, bool dna)
        {
            Name = name; Colour = colour; Excitation = excitation; Emission = emission; StainsDna = dna;
        }

        // Within a colour the first one is offered first.
        public static readonly Dye[] All = {
            new Dye("DAPI", "Blue", 359, 461, true),
            new Dye("Hoechst 33342", "Blue", 352, 455, true),
            new Dye("Hoechst 33258", "Blue", 352, 455, true),
            new Dye("Alexa Fluor 405", "Blue", 401, 422, false),
            new Dye("FITC", "Green", 498, 517, false),
            new Dye("Alexa Fluor 488", "Green", 499, 520, false),
            new Dye("GFP", "Green", 488, 507, false),
            new Dye("SpectrumGreen", "Green", 0, 0, false),
            new Dye("Cy2", "Green", 492, 508, false),
            new Dye("ATTO 488", "Green", 500, 520, false),
            new Dye("Cy3", "Red", 554, 566, false),
            new Dye("TRITC", "Red", 552, 578, false),
            new Dye("Texas Red", "Red", 595, 613, false),
            new Dye("Alexa Fluor 555", "Red", 553, 568, false),
            new Dye("Alexa Fluor 594", "Red", 590, 618, false),
            new Dye("SpectrumOrange", "Red", 554, 587, false),
            new Dye("Cy3.5", "Red", 576, 589, false),
            new Dye("Quasar 570", "Red", 548, 566, false),
            new Dye("mCherry", "Red", 587, 610, false),
            new Dye("Cy5", "Magenta", 644, 662, false),
            new Dye("Alexa Fluor 647", "Magenta", 650, 671, false),
            new Dye("DY647", "Magenta", 0, 0, false),
            new Dye("ATTO 647N", "Magenta", 646, 664, false),
            new Dye("Quasar 670", "Magenta", 647, 666, false),
            new Dye("SpectrumAqua", "Cyan", 0, 0, false),
            new Dye("ATTO 425", "Cyan", 439, 485, false),
            new Dye("DEAC", "Cyan", 0, 0, false)
        };

        private static string Bare(string s) { return s.Replace(" ", "").Replace("-", "").Replace("_", "").ToUpperInvariant(); }

        public static Dye Find(string name)
        {
            string wanted = Bare(name ?? "");
            if (wanted == "EGFP") wanted = "GFP";
            if (wanted == "FLUORESCEIN") wanted = "FITC";
            foreach (Dye d in All) if (Bare(d.Name) == wanted) return d;
            return null;
        }

        /// <summary>The dye named in a file name such as "slide3_DAPI.tif".</summary>
        public static Dye InFileName(string name)
        {
            foreach (string part in name.Split(' ', '_', '-', '.', '(', ')', '+'))
                if (Find(part) != null) return Find(part);
            string bare = Bare(name);
            foreach (Dye d in All) if (d.Name.Length > 5 && bare.Contains(Bare(d.Name))) return d;
            return null;
        }

        public static List<string> Names(string colour)
        {
            List<string> first = new List<string>(), rest = new List<string>();
            foreach (Dye d in All) (d.Colour == colour ? first : rest).Add(d.Name);
            first.AddRange(rest);
            return first;
        }

        public static string Lookalikes(string name)
        {
            Dye d = Find(name);
            if (d == null) return "Guess from the colour.";
            List<string> same = Names(d.Colour);
            same.Remove(d.Name);
            return "Guess. Could also be " + same[0] + " or " + same[1] + ".";
        }

        public static string About(string name)
        {
            Dye d = Find(name);
            if (d == null) return "";
            if (d.Emission == 0) return d.Name + ": see the maker's data sheet for its wavelengths.";
            return d.Name + " glows most at " + d.Emission + " nm (excite near " + d.Excitation + ").";
        }
    }
}
