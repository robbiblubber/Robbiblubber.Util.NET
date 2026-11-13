namespace Robbiblubber.Util.PdfText;

using System.Text.RegularExpressions;



partial class PdfTextExtractor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _OcrTextScore                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	
	/// <summary>This class defines the internal logic for scoring OCR text based on the presence of common words.</summary>
	protected static partial class _OcrTextScore
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public static methods                                                                                        //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Calculates the real word count in the given text based on the configured score words.</summary>
		/// <param name="text">The text to analyze.</param>
		/// <param name="options">The options containing the score words.</param>
		/// <returns>Returns the count of real words found in the text.</returns>
		public static int RealWordCount(string text, Options options)
		{
			int rval = 0;

			foreach(Match m in _WordRegex().Matches(text))
			{
				if(options._ScoreWords.Contains(m.Value)) { rval++; }
			}

			return rval;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private static methods                                                                                       //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		
		[GeneratedRegex(@"[A-Za-zÄÖÜäöüß]{2,}")]
		private static partial Regex _WordRegex();
	}
}
