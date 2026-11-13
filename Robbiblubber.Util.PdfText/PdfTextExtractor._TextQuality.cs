namespace Robbiblubber.Util.PdfText;


partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _TextQuality                                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This class provides methods for evaluating the quality of extracted text.</summary>
    protected static class _TextQuality
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // protected methods                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Determines whether the given tokens are likely to represent usable text.</summary>
        /// <param name="tokens">The tokens to evaluate.</param>
        /// <returns>Returns TRUE if the tokens represent usable text; otherwise, FALSE.</returns>
        public static bool LooksUsable(IReadOnlyList<string> tokens)
        {
            if(tokens.Count == 0) return false;

            double singles = ((double) tokens.Count(m => m.Length == 1) / tokens.Count);
            double wordish = ((double) tokens.Count(m => m.Length >= 2 && m.Count(char.IsLetterOrDigit) / (double) m.Length >= 0.6) / tokens.Count);

            if(singles > 0.40) { return false; }
            if(wordish < 0.35 && singles > 0.15) { return false; }

            return true;
        }
    }
}
