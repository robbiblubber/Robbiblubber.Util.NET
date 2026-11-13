namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] ResultPage                                                                                               //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This class represents the result of extracting text from a single page of a PDF document.</summary>
    public record class ResultPage
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a new instance of this class.</summary>
        /// <param name="pageNumber">The 1-based page number.</param>
        /// <param name="text">The extracted text for the page.</param>
        /// <param name="source">The source of the extracted text.</param>
        /// <param name="ocrConfidence">The OCR confidence, or null if no OCR was performed.</param>
        public ResultPage(int pageNumber, string text, PageSource source, float? ocrConfidence = null)
        {
            PageNumber = pageNumber;
            Text = text;
            Source = source;
            OcrConfidence = ocrConfidence;
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the 1-based page number.</summary>
        public int PageNumber
        {
            get;
        }


        /// <summary>Gets the extracted text for the page.</summary>
        public string Text
        {
            get;
        }


        /// <summary>Gets the source of the extracted text.</summary>
        public PageSource Source
        {
            get;
        }


        /// <summary>Gets the OCR confidence, or null if no OCR was performed.</summary>
        public float? OcrConfidence
        {
            get;
        }
    }
}
