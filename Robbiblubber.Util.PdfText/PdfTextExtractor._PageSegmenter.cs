namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _PageSegmenter                                                                                           //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>This class provides methods for segmenting a page into blocks of text based on spatial layout.</summary>
    protected static class _PageSegmenter
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private constants                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Minimal number of lines in a block, keeps tables with few lines from being split into columns.</summary>
        private const int MIN_CUT_BLOCK_LINES = 4;



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public static methods                                                                                        //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Segments a list of positioned text elements into blocks based on spatial layout.</summary>
        /// <param name="words">The list of positioned text elements.</param>
        /// <param name="charWidth">The average character width.</param>
        /// <param name="lineHeight">The average line height.</param>
        /// <param name="depth">The current recursion depth.</param>
        /// <returns>Returns a list of blocks, each block being a list of positioned text elements.</returns>
        public static List<List<_PositionedText>> Segment(IReadOnlyList<_PositionedText> words, double charWidth, double lineHeight, int depth = 0)
        {
            List<List<_PositionedText>> rval = new();

            if(words.Count <= 1 || depth > 24)
            {
                rval.Add(words.ToList());
                return rval;
            }

            double? hcut = _TopHorizontalGap(words, 1.4 * lineHeight);
            if(hcut is {} c)
            {
                List<_PositionedText> top = words.Where(m => m.VerticalCenter >= c).ToList();
                List<_PositionedText> bottom = words.Where(m => m.VerticalCenter < c).ToList();

                if(top.Count > 0 && bottom.Count > 0)
                {
                    rval.AddRange(Segment(top, charWidth, lineHeight, depth + 1));
                    rval.AddRange(Segment(bottom, charWidth, lineHeight, depth + 1));

                    return rval;
                }
            }

            List<double> vcuts = _VerticalGutters(words, charWidth, 2.2 * charWidth);

            if(vcuts.Count > 0)
            {
                List<_Line> lines = _LineLayout.GroupIntoLines(words, lineHeight);

                vcuts.RemoveAll(cut => _SeparatesListMarker(lines, cut, charWidth));

                if(vcuts.Count > 0)
                {
                    List<List<_PositionedText>> cols = _SplitByX(words, vcuts);
                    if(cols.Count >= 2)
                    {
                        int blockLines = lines.Count;
                        List<int> lineCounts = cols.Select(m => _LineLayout.GroupIntoLines(m, lineHeight).Count).ToList();

                        if(blockLines >= MIN_CUT_BLOCK_LINES && lineCounts.All(m => m >= 2))
                        {
                            if(!_IsTabular(words, charWidth, lineHeight))
                            {
                                foreach(List<_PositionedText> i in cols) { rval.AddRange(Segment(i, charWidth, lineHeight, depth + 1)); }
                                return rval;
                            }
                        }
                    }
                }
            }

            rval.Add(words.ToList());
            return rval;
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private static methods                                                                                       //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Heuristically detects if a block of text is likely a table.</summary>
        /// <param name="words">The list of positioned text elements.</param>
        /// <param name="charWidth">The average character width.</param>
        /// <param name="lineHeight">The average line height.</param>
        /// <returns>Returns TRUE if the block is likely a table, otherwise returns FALSE.</returns>
        private static bool _IsTabular(IReadOnlyList<_PositionedText> words, double charWidth, double lineHeight)
        {
            List<_Line> lines = _LineLayout.GroupIntoLines(words, lineHeight);
            if(lines.Count < 3) return false;

            double gap = 1.4 * charWidth;
            List<int> cellCounts = lines.Select(line => _LineLayout.CountCells(line.Words, gap)).ToList();

            int tabularLines = cellCounts.Count(count => count >= 3);
            int structuredLines = cellCounts.Count(count => count >= 2);

            return ((tabularLines >= 3) && (structuredLines > 0) && ((double) tabularLines / structuredLines >= 0.6));
        }


        /// <summary>Finds the Y-coordinate of the top horizontal gap, if it is larger than a given minimum height.</summary>
        /// <param name="words">The list of positioned text elements.</param>
        /// <param name="hmin">The minimum height of the gap to consider.</param>
        /// <returns>Returns the Y-coordinate of the top horizontal gap, or null if no such gap exists.</returns>
        private static double? _TopHorizontalGap(IReadOnlyList<_PositionedText> words, double hmin)
        {
            IEnumerable<(double Lo, double Hi)> intervals = words.Select(m => (Lo: m.Bottom, Hi: m.Top)).OrderBy(m => m.Lo).ToList();
            List<(double Lo, double Hi)> merged = new();

            foreach((double Lo, double Hi) i in intervals)
            {
                if(merged.Count > 0 && i.Lo <= merged[^1].Hi)
                {
                    merged[^1] = (merged[^1].Lo, Math.Max(merged[^1].Hi, i.Hi));
                }
                else { merged.Add(i); }
            }

            double? best = null;
            for(int i = 0; i < merged.Count - 1; i++)
            {
                double gapLo = merged[i].Hi;
                double gapHi = merged[i + 1].Lo;

                if(gapHi - gapLo > hmin)
                {
                    double mid = ((gapLo + gapHi) / 2);
                    if(best is null || mid > best) { best = mid; }
                }
            }

            return best;
        }


        /// <summary>Finds the X-coordinates of vertical gutters (large empty spaces) between blocks of text.</summary>
        /// <param name="words">The list of positioned text elements.</param>
        /// <param name="charWidth">The average character width.</param>
        /// <param name="vmin">The minimum width of the gutter to consider.</param>
        /// <returns>Returns a list of X-coordinates of vertical gutters.</returns>
        private static List<double> _VerticalGutters(IReadOnlyList<_PositionedText> words, double charWidth, double vmin)
        {
            double x0 = words.Min(m => m.Left);
            double x1 = words.Max(m => m.Right);
            double yBottom = words.Min(m => m.Bottom);
            double yTop = words.Max(m => m.Top);
            double h = yTop - yBottom;

            if(h <= 0) h = 1;

            double step = Math.Max(charWidth / 2, 1);
            int n = (int)((x1 - x0) / step) + 2;

            List<(double Lo, double Hi)>[] bins = new List<(double Lo, double Hi)>[n + 2];
            for(int i = 0; i < bins.Length; i++) { bins[i] = new List<(double, double)>(); }

            foreach(_PositionedText i in words)
            {
                int a = Math.Max(0, (int)((i.Left - x0) / step));
                int b = Math.Min(n, (int)((i.Right - x0) / step));
                
                for(int k = a; k <= b; k++) bins[k].Add((i.Bottom, i.Top));
            }

            bool empty(int i) => _Covered(bins[i]) / h < 0.04;
            List<double> cuts = new();
            int idx = 0;

            while(idx <= n)
            {
                if(empty(idx))
                {
                    int j = idx;
                    while(j <= n && empty(j)) { j++; }

                    if((j - idx) * step >= vmin && idx > 0 && j <= n)
                    {
                        cuts.Add(x0 + (idx + j) / 2.0 * step);
                    }
                    idx = j;
                }
                else { idx++; }
            }

            return cuts;
        }


        /// <summary>Calculates the total length covered by a list of intervals.</summary>
        /// <param name="ivs">The list of intervals.</param>
        /// <returns>The total length covered by the intervals.</returns>
        private static double _Covered(List<(double Lo, double Hi)> ivs)
        {
            if(ivs.Count == 0) return 0;

            ivs.Sort((p, q) => p.Lo.CompareTo(q.Lo));
            double total = 0, cs = ivs[0].Lo, ce = ivs[0].Hi;

            for(int i = 1; i < ivs.Count; i++)
            {
                var (s, e) = ivs[i];
                if(s > ce)
                {
                    total += (ce - cs);
                    cs = s;
                    ce = e;
                }
                else { ce = Math.Max(ce, e); }
            }

            return (total + ce - cs);
        }


        /// <summary>Splits a list of positioned text elements into segments based on given X-coordinate cuts.</summary>
        /// <param name="words">The list of positioned text elements.</param>
        /// <param name="cuts">The list of X-coordinate cuts.</param>
        /// <returns>Returns a list of segments, each segment being a list of positioned text elements.</returns>
        private static List<List<_PositionedText>> _SplitByX(IReadOnlyList<_PositionedText> words, List<double> cuts)
        {
            List<double> bounds = [double.NegativeInfinity, .. cuts, double.PositiveInfinity];
            List<List<_PositionedText>> cols = new();

            for(int i = 0; i < bounds.Count - 1; i++)
            {
                double lo = bounds[i];
                double hi = bounds[i + 1];
                
                List<_PositionedText> seg = words.Where(m => m.HorizontalCenter >= lo && m.HorizontalCenter < hi).ToList();
                if(seg.Count > 0) cols.Add(seg);
            }

            return cols;
        }


        /// <summary>Determines whether a vertical cut would separate a list marker from its text.</summary>
        /// <param name="lines">The text lines, with words sorted from left to right.</param>
        /// <param name="cut">The X-coordinate of the proposed cut.</param>
        /// <param name="charWidth">The estimated typical character width.</param>
        /// <returns>Returns TRUE if the cut would separate a list marker from its text.</returns>
        private static bool _SeparatesListMarker(IReadOnlyList<_Line> lines, double cut, double charWidth)
        {
            double maxGap = 4.0 * charWidth;

            foreach(_Line line in lines)
            {
                for(int i = 0; i < line.Words.Count - 1; i++)
                {
                    _PositionedText marker = line.Words[i];
                    if(!(marker.Text.Trim() is "•" or "◦" or "▪" or "▫" or "‣" or "⁃")) { continue; }

                    _PositionedText content = line.Words[i + 1];

                    double gap = content.Left - marker.Right;
                    if(gap <= 0 || gap > maxGap) { continue; }
                    if(!content.Text.Any(char.IsLetterOrDigit)) { continue; }
                    
                    if(cut >= marker.Right && cut <= content.Left) { return true; }
                }
            }

            return false;
        }
    }
}
