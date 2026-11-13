namespace Robbiblubber.Util.PdfText;

using System.Text;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _NoiseFilter                                                                                             //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>This class provides methods for filtering out noise from extracted text.</summary>
	protected static class _NoiseFilter
    {
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private constants                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Characters that are allowed in number-like tokens.</summary>
		private const string _NUM_CHARS = ".,:/%+-€$";



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public static methods                                                                                        //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Removes lines that are likely to be noise, and collapses multiple blank lines into one.</summary>
		/// <param name="text">The text to clean.</param>
		/// <returns>Returns the cleaned text.</returns>
		public static string Clean(string text)
        {
            StringBuilder sb = new();
            int blankRun = 0;

            foreach(string line in text.Split('\n'))
            {
                if(_IsGarbage(line)) continue;

                if(line.Trim().Length == 0)
                {
                    if(++blankRun > 1) continue;
                }
                else blankRun = 0;

                sb.Append(line).Append('\n');
            }

            return sb.ToString().TrimEnd('\n');
        }



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private static methods                                                                                       //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Determines whether a line is likely to be noise.</summary>
		/// <param name="line">The line to check.</param>
		/// <returns>Returns TRUE if the line is likely to be noise; otherwise returns FALSE.</returns>
		private static bool _IsGarbage(string line)
        {
            string s = line.Trim();
            if((s.Length == 0) || (s[0] == '|')) { return false; }

            string[] tokens = s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            return !tokens.Any(_IsMeaningful);
        }


        /// <summary>Determines whether a token is likely to be meaningful.</summary>
        /// <param name="token">The token to check.</param>
        /// <returns>Returns TRUE if the token is likely to be meaningful; otherwise returns FALSE.</returns>
        private static bool _IsMeaningful(string token)
        {
            return (_LongestLetterRun(token) >= 3 || _IsNumberLike(token));
        }


		/// <summary>Finds the length of the longest run of consecutive letters in a token.</summary>
		/// <param name="token">The token to check.</param>
		/// <returns>Returns the length of the longest run of consecutive letters in the token.</returns>
		private static int _LongestLetterRun(string token)
        {
            int best = 0, cur = 0;
            foreach(char c in token)
            {
                if(char.IsLetter(c))
                {
                    cur++;
                    if(cur > best) { best = cur; }
                }
                else cur = 0;
            }

            return best;
        }


		/// <summary>Determines whether a token is number-like.</summary>
		/// <param name="token">The token to check.</param>
		/// <returns>Returns TRUE if the token is number-like; otherwise returns FALSE.</returns>
		private static bool _IsNumberLike(string token)
        {
            int digits = token.Count(char.IsDigit);
            
            if(digits < 2) return false;
            return token.All(m => char.IsDigit(m) || _NUM_CHARS.IndexOf(m) >= 0);
        }
    }
}
