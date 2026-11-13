namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _LineLayout                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>This class provides methods for analyzing and grouping text lines within a PDF page.</summary>
    protected static class _LineLayout
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private constants                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Symbols that can be attached to other text and should not form their own line.</summary>
        private static readonly HashSet<string> _ATTACHABLE_SYMBOLS = [ "€", "$", "£", "¥", "¢", "%" ];



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public static methods                                                                                        //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Groups words into lines based on their vertical position.</summary>
        /// <param name="words">List of positioned text elements to group into lines.</param>
        /// <param name="lineHeight">Estimated line height to determine grouping tolerance.</param>
        /// <returns>Returns a list of text lines, each containing a list of words that belong to that line.</returns>
        public static List<_Line> GroupIntoLines(IReadOnlyList<_PositionedText> words, double lineHeight)
        {
            double tolerance = lineHeight * 0.5;
            List<_Line> lines = new List<_Line>();

            foreach(_PositionedText i in words.OrderByDescending(m => m.VerticalCenter))
            {
                _Line? line = lines.Count > 0 ? lines[^1] : null;
                if(line is not null && Math.Abs(line.Center - i.VerticalCenter) <= tolerance)
                {
                    line.Words.Add(i);
                    line.Center = line.Words.Average(m => m.VerticalCenter);
                }
                else
                {
                    _Line l = new() { Center = i.VerticalCenter };
                    l.Words.Add(i);
                    lines.Add(l);
                }
            }

            foreach(_Line i in lines) { i.Words.Sort((a, b) => a.Left.CompareTo(b.Left)); }

            return _MergeOrphanSymbolLines(lines, lineHeight);
        }


        /// <summary>Estimates the average character width based on the provided words.</summary>
        /// <param name="words">List of positioned text elements to analyze for character width estimation.</param>
        /// <returns>Returns the estimated average character width calculated from the provided words.</returns>
        public static double EstimateCharWidth(IReadOnlyList<_PositionedText> words)
        {
            return _Median(words.Where(m => m.Text.Length > 0 && m.Width > 0).Select(m => m.Width / m.Text.Length).ToList());
        }


        /// <summary>Estimates the line height based on the provided words.</summary>
        /// <param name="words">List of positioned text elements to analyze for line height estimation.</param>
        /// <returns>Returns the estimated line height calculated from the provided words.</returns>
        public static double EstimateLineHeight(IReadOnlyList<_PositionedText> words)
        {
            return _Median(words.Select(m => m.Height).Where(m => m > 0).ToList());
        }


        /// <summary>Counts the number of text cells in a line based on the horizontal gaps between words.</summary>
        /// <param name="sortedWords">List of positioned text elements sorted by their left position.</param>
        /// <param name="gap">Threshold gap to determine when a new cell starts based on the horizontal distance between words.</param>
        /// <returns>Returns the estimated number of text cells in a line based on the provided words and gap threshold.</returns>
        public static int CountCells(IReadOnlyList<_PositionedText> sortedWords, double gap)
        {
            if(sortedWords.Count == 0) { return 0; }

            int n = 1;
            for(int i = 1; i < sortedWords.Count; i++)
            {
                if(sortedWords[i].Left - sortedWords[i - 1].Right > gap) n++;
            }

            return n;
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private static methods                                                                                        //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Calculates the median value from a list of doubles.</summary>
        /// <param name="values">List of double values to calculate the median from.</param>
        /// <returns>Returns the median value of the provided list of doubles.</returns>
        private static double _Median(List<double> values)
        {
            if(values.Count == 0) return 0;

            values.Sort();
            int mid = values.Count / 2;

            return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2.0;
        }


        /// <summary>Merges lines that consist solely of attachable symbols into the nearest line if they are within a certain distance.</summary>
        /// <param name="lines">List of text lines to process for merging orphan symbol lines.</param>
        /// <param name="lineHeight">Estimated line height to determine merging threshold.</param>
        /// <returns>Returns a list of text lines with orphan symbol lines merged into their nearest line where applicable.</returns>
        private static List<_Line> _MergeOrphanSymbolLines(List<_Line> lines, double lineHeight)
        {
            if(lines.Count < 2) return lines;

            List<double> centers = lines.Select(m => m.Center).OrderByDescending(m => m).ToList();
            List<double> pitches = new();

            for(int i = 1; i < centers.Count; i++)
            {
                double d = Math.Abs(centers[i - 1] - centers[i]);
                if(d > lineHeight * 0.3) pitches.Add(d);
            }

            double pitch = _Median(pitches);
            if(pitch <= 0) { pitch = lineHeight * 1.4; }
            double threshold = pitch * 0.5;

            List<_Line> keep = new();
            foreach(_Line i in lines)
            {
                if(i.Words.All(m => _ATTACHABLE_SYMBOLS.Contains(m.Text)))
                {
                    _Line? nearest = null;
                    double best = double.MaxValue;

                    foreach(_Line other in lines)
                    {
                        if(ReferenceEquals(other, i)) continue;

                        double d = Math.Abs(other.Center - i.Center);
                        if(d < best) { best = d; nearest = other; }
                    }
                    if(nearest is not null && best < threshold)
                    {
                        nearest.Words.AddRange(i.Words);
                        nearest.Words.Sort((a, b) => a.Left.CompareTo(b.Left));
                        continue;
                    }
                }

                keep.Add(i);
            }

            return keep.Where(m => m.Words.Count > 0).ToList();
        }
    }
}
