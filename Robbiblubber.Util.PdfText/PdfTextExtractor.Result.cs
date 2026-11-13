namespace Robbiblubber.Util.PdfText;

using System.Collections;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] Result                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This class represents the result of a text extraction operation.</summary>
    public record class Result: IEnumerable<ResultPage>
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a new instance of this class.</summary>
        /// <param name="pages">The list of extracted pages.</param>
        public Result(IReadOnlyList<ResultPage> pages)
        {
            Pages = pages;
        }



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                              //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the extracted pages.</summary>
        public IReadOnlyList<ResultPage> Pages
        {
            get;
        }


        /// <summary>Gets the complete extracted text.</summary>
        public string Text
        {
            get
            {
                return string.Join("\n\n", Pages.Select(m => m.Text));
            }
        }



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public methods                                                                                                 //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets all OCR pages whose confidence is below the specified threshold.</summary>
        public IEnumerable<ResultPage> LowConfidence(float threshold = 0.70f)
        {
            return Pages.Where(m => m.Source == PageSource.OCR && m.OcrConfidence.HasValue && m.OcrConfidence.Value < threshold);
        }



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // [interface] IEnumerable<ResultPage>                                                                            //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets an enumerator that iterates through the collection of extracted pages.</summary>
        /// <returns>Returns an enumerator that can be used to iterate through the collection of extracted pages.</returns>
        IEnumerator<ResultPage> IEnumerable<ResultPage>.GetEnumerator()
        {
            return Pages.GetEnumerator();
        }



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // [interface] IEnumerable                                                                                        //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Gets an enumerator that iterates through the collection of extracted pages.</summary>
        /// <returns>Returns an enumerator that can be used to iterate through the collection of extracted pages.</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return Pages.GetEnumerator();
        }
    }
}
