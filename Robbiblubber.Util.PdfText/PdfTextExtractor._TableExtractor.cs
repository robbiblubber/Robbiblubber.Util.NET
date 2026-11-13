namespace Robbiblubber.Util.PdfText;

using System.Text;

using UglyToad.PdfPig.DocumentLayoutAnalysis;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _TableExtractor                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>This class provides methods to extract tables from a collection of positioned text elements.</summary>
    protected static class _TableExtractor
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public static methods                                                                                        //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Extracts text from a collection of positioned text elements, identifying and rendering tables based on their layout.</summary>
        /// <param name="wordsEnum">An enumerable collection of positioned text elements to be processed.</param>
        /// <param name="format">The desired output format for tables (e.g., Markdown or TSV).</param>
        /// <returns>Returns a string containing the extracted text, with tables rendered in the specified format.</returns>
        public static string Extract(IEnumerable<_PositionedText> wordsEnum, TableFormat format)
        {
            List<_PositionedText> words = wordsEnum.Where(m => !string.IsNullOrWhiteSpace(m.Text)).ToList();
            if(words.Count == 0) { return string.Empty; }

            double charWidth = _LineLayout.EstimateCharWidth(words);
            double lineHeight = _LineLayout.EstimateLineHeight(words);
            if(charWidth <= 0) charWidth = 1;
            if(lineHeight <= 0) lineHeight = 1;

            double gap = 1.4 * charWidth;
            List<_Line> lines = _LineLayout.GroupIntoLines(words, lineHeight);

            List<(bool IsTable, List<_Line> Lines)> segments = new();
            List<_Line> region = new();
            List<_Line> textBuffer = new();
            double? prevCenter = null;

            void flushText()
            {
                if(textBuffer.Count > 0)
                {
                    segments.Add((false, [.. textBuffer]));
                    textBuffer.Clear();
                }
            }

            void closeRegion()
            {
                if(region.Count == 0) return;                
                List<double> bounds = ((region.Count >= 2) ? _ColumnBoundaries(region, gap, charWidth) : new());

                if(region.Count >= 2 && bounds.Count >= 1)
                {
                    flushText();
                    segments.Add((true, new(region)));
                }
                else { textBuffer.AddRange(region); }

                region.Clear();
            }

            foreach(_Line i in lines)
            {
                bool tabular = _CellCount(i.Words, gap) >= 3;
                bool bigGap = ((prevCenter is { } pc) && ((pc - i.Center) > (1.8 * lineHeight)));
                prevCenter = i.Center;

                if(tabular)
                {
                    if(region.Count > 0 && bigGap) { closeRegion(); }
                    region.Add(i);
                }
                else
                {
                    closeRegion();
                    textBuffer.Add(i);
                }
            }
            closeRegion();
            flushText();

            StringBuilder sb = new();
            foreach(var (isTable, segLines) in segments)
            {
                if(isTable)
                {
                    sb.AppendLine(_RenderTable(segLines, gap, charWidth, format));
                }
                else { sb.AppendLine(_LayoutTextRenderer.Render(segLines.SelectMany(m => m.Words))); }

                sb.AppendLine();
            }

            return sb.ToString().TrimEnd();
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private static methods                                                                                       //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Counts the number of cells in a line based on the horizontal gaps between words.</summary>
        /// <param name="words">The list of positioned text elements in the line.</param>
        /// <param name="gap">The horizontal gap threshold to determine cell boundaries.</param>
        /// <returns>Returns the number of cells in the line.</returns>
        private static int _CellCount(List<_PositionedText> words, double gap)
        {
            if(words.Count == 0) { return 0; }

            int rval = 1;
            for(int i = 1; i < words.Count; i++)
            {
                if((words[i].Left - words[i - 1].Right) > gap) { rval++; }
            }

            return rval;
        }


        /// <summary>Determines the column boundaries for a region of lines based on the gaps between words.</summary>
        /// <param name="region">The list of lines in the region to analyze.</param>
        /// <param name="gap">The horizontal gap threshold to determine column boundaries.</param>
        /// <param name="charWidth">The estimated character width, used to set tolerance for clustering column boundaries.</param>
        /// <returns>Returns a list of double values representing the x-coordinates of the column boundaries.</returns>
        private static List<double> _ColumnBoundaries(List<_Line> region, double gap, double charWidth)
        {
            List<List<double>> rowSeps = new();

            foreach(_Line ln in region)
            {
                List<double> seps = new();

                for(int i = 1; i < ln.Words.Count; i++)
                {
                    if((ln.Words[i].Left - ln.Words[i - 1].Right) > gap)
                    {
                        seps.Add((ln.Words[i - 1].Right + ln.Words[i].Left) / 2);
                    }
                }

                rowSeps.Add(seps);
            }

            List<int> counts = rowSeps.Select(m => m.Count + 1).ToList();
            if(counts.Count > 0)
            {
                int k = counts.GroupBy(m => m).OrderByDescending(m => m.Count()).ThenByDescending(m => m.Key).First().Key;
                List<List<double>> kRows = rowSeps.Where(m => (m.Count + 1 == k)).ToList();

                if((k >= 2) && (kRows.Count >= Math.Max(2, (int) (0.5 * region.Count))))
                {
                    List<double> bounds = new();
                    for(int i = 0; i < k - 1; i++)
                    {
                        bounds.Add(kRows.Average(m => m[i]));
                    }

                    return bounds;
                }
            }

            List<double> all = rowSeps.SelectMany(m => m).OrderBy(m => m).ToList();
            double tol = charWidth * 1.5;
            int minSupport = Math.Max(2, (int)(0.5 * region.Count));

            List<double> clustered = new();
            List<double> cluster = new();

            foreach(double i in all)
            {
                if((cluster.Count > 0) && (i - cluster[^1] <= tol))
                {
                    cluster.Add(i);
                }
                else
                {
                    if(cluster.Count >= minSupport) { clustered.Add(cluster.Average()); }

                    cluster.Clear();
                    cluster.Add(i);
                }
            }
            if(cluster.Count >= minSupport) { clustered.Add(cluster.Average()); }

            return clustered;
        }


        /// <summary>Determines the column index for a given horizontal center position based on the column boundaries.</summary>
        /// <param name="center">The horizontal center position to classify into a column.</param>
        /// <param name="bounds">The list of column boundary x-coordinates.</param>
        /// <returns>Returns the index of the column that the center position belongs to, based on the provided boundaries.</returns>
        private static int _ColumnOf(double center, List<double> bounds)
        {
            int rval = 0;
            while(rval < bounds.Count && center >= bounds[rval]) rval++;

            return rval;
        }


        /// <summary>Renders a region of lines as a table in the specified format.</summary>
        /// <param name="region">The list of lines in the region to render as a table.</param>
        /// <param name="gap">The horizontal gap threshold used to determine column boundaries.</param>
        /// <param name="charWidth">The estimated character width, used to set tolerance for clustering column boundaries.</param>
        /// <param name="format">The desired output format for the table.</param>
        /// <returns>Returns a string containing the rendered table in the specified format.</returns>
        private static string _RenderTable(List<_Line> region, double gap, double charWidth, TableFormat format)
        {
            List<double> bounds = _ColumnBoundaries(region, gap, charWidth);
            int ncol = bounds.Count + 1;
            List<string[]> rows = new();

            foreach(_Line i in region)
            {
                string[] cells = new string[ncol];
                for(int k = 0; k < ncol; k++) { cells[k] = string.Empty; }

                foreach(_PositionedText k in i.Words)
                {
                    int c = _ColumnOf(k.HorizontalCenter, bounds);
                    cells[c] = ((cells[c].Length == 0) ? k.Text : (cells[c] + " " + k.Text));
                }

                rows.Add(cells);
            }

            return ((format == TableFormat.TSV) ? _ToTsv(rows) : _ToMarkdown(rows, ncol));
        }


        /// <summary>Converts a list of rows into a Markdown-formatted table string.</summary>
        /// <param name="rows">The list of rows, where each row is an array of cell strings.</param>
        /// <param name="ncol">The number of columns in the table.</param>
        /// <returns>Returns a string containing the table formatted in Markdown.</returns>
        private static string _ToMarkdown(List<string[]> rows, int ncol)
        {
            static string esc(string s) => s.Replace("|", "\\|");

            StringBuilder sb = new();
            sb.Append("| ").Append(string.Join(" | ", rows[0].Select(esc))).AppendLine(" |");
            sb.Append('|').Append(string.Join("|", Enumerable.Repeat("---", ncol))).AppendLine("|");

            foreach(string[] i in rows.Skip(1))
            {
                sb.Append("| ").Append(string.Join(" | ", i.Select(esc))).AppendLine(" |");
            }

            return sb.ToString().TrimEnd();
        }


        /// <summary>Converts a list of rows into a TSV-formatted string.</summary>
        /// <param name="rows">The list of rows, where each row is an array of cell strings.</param>
        /// <returns>Returns a string containing the table formatted in TSV.</returns>
        private static string _ToTsv(List<string[]> rows)
        {
            StringBuilder sb = new();
            foreach(string[] i in rows)
            {
                sb.AppendLine(string.Join("\t", i.Select(m => m.Replace("\t", " "))));
            }

            return sb.ToString().TrimEnd();
        }
    }
}
