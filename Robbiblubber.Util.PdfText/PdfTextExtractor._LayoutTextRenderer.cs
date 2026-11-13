namespace Robbiblubber.Util.PdfText;

using System.Text;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _LayoutTextRenderer                                                                                      //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This class provides methods to render text from a collection of positioned text elements, preserving the layout as closely as possible.</summary>
    protected static class _LayoutTextRenderer
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private constants                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>A vertical gap larger than this multiple of the typical line pitch is treated as a paragraph break.</summary>
        private const double PARAGRAPH_PITCH_FACTOR = 1.5;

        /// <summary>Maximum number of blank lines inserted for a single (large) gap.</summary>
        private const int MAX_BLANK_LINES = 3;



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public static methods                                                                                        //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Renders text from a collection of positioned text elements, preserving the layout as closely as possible.</summary>
        /// <param name="wordsEnum">The collection of positioned text elements to render.</param>
        /// <returns>Returns a string representing the rendered text, with layout preserved as closely as possible.</returns>
        public static string Render(IEnumerable<_PositionedText> wordsEnum)
        {
            List<_PositionedText> words = wordsEnum.Where(m => !string.IsNullOrWhiteSpace(m.Text)).ToList();
            if(words.Count == 0) { return string.Empty; }

            double charWidth = _LineLayout.EstimateCharWidth(words);
            double lineHeight = _LineLayout.EstimateLineHeight(words);
            if(charWidth <= 0) charWidth = 1;
            if(lineHeight <= 0) lineHeight = 1;

            double pageLeft = words.Min(m => m.Left);
            List<_Line> lines = _LineLayout.GroupIntoLines(words, lineHeight);

            double pitch = _EstimateLinePitch(lines, lineHeight);

            StringBuilder sb = new();
            double? previousCenter = null;

            foreach(_Line i in lines)
            {
                if(previousCenter is {} prev)
                {
                    double gap = prev - i.Center;
                    if(gap > PARAGRAPH_PITCH_FACTOR * pitch)
                    {
                        int blanks = Math.Min((int) Math.Round(gap / pitch) - 1, MAX_BLANK_LINES);
                        for(int k = 0; k < blanks; k++) { sb.AppendLine(); }
                    }
                }
                previousCenter = i.Center;

                StringBuilder row = new();
                foreach(_PositionedText w in i.Words)
                {
                    int col = (int) Math.Round((w.Left - pageLeft) / charWidth);
                    if(col <= row.Length) { col = row.Length + 1; }

                    row.Append(' ', col - row.Length);
                    row.Append(w.Text);
                }

                sb.AppendLine(row.ToString().TrimEnd());
            }

            return sb.ToString().TrimEnd();
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private static methods                                                                                       //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Estimates the typical (single-spaced) line pitch from the spacing between consecutive lines.</summary>
        /// <param name="lines">The lines, ordered from top to bottom (descending vertical center).</param>
        /// <param name="fallback">A fallback value used when the pitch cannot be derived (e.g. fewer than two lines).</param>
        /// <returns>Returns the estimated single-line pitch.</returns>
        private static double _EstimateLinePitch(IReadOnlyList<_Line> lines, double fallback)
        {
            if(lines.Count < 2) { return Math.Max(fallback, 1); }

            List<double> gaps = new(lines.Count - 1);
            for(int i = 1; i < lines.Count; i++)
            {
                double g = lines[i - 1].Center - lines[i].Center;
                if(g > 0) { gaps.Add(g); }
            }

            if(gaps.Count == 0) { return Math.Max(fallback, 1); }

            gaps.Sort();

            double smallest = gaps[0];
            List<double> tight = gaps.Where(m => m <= smallest * PARAGRAPH_PITCH_FACTOR).ToList();
            double pitch = (tight.Count > 0 ? tight[tight.Count / 2] : gaps[gaps.Count / 2]);

            return (pitch > 0 ? pitch : Math.Max(fallback, 1));
        }
    }
}