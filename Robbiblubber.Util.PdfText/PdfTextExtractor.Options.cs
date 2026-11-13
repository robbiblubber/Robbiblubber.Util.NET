namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] Options                                                                                                  //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>This class defines the options for configuring the PDF text extraction process.</summary>
    public class Options
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // protected members                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>A list of common words to score for relevance in the extracted text.</summary>
        protected internal HashSet<string> _ScoreWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the","and","for","with","from","this","that","you","your","are","was","not",
            "invoice","total","date","name","address","city","country","phone","email",
            "payment","method","shipping","price","quantity","size","item","number","unit",
            "net","vat","grand","paid","card","mastercard","visa","amount","sum","subtotal",
            "account","bank","iban","swift","order","delivery","customer","registry","contact",
            "united","kingdom","london","austria","vienna","germany","munich","street","road",
            "der","die","das","und","mit","von","für","bei","auf","ist","sind","nicht","sie",
            "rechnung","betrag","summe","netto","brutto","datum","adresse","stadt","land",
            "telefon","zahlung","lieferung","kunde","bestellung","straße","konto","gesamt",
            "mehrwertsteuer","steuer","währung","euro","gmbh","nummer","seite","name"
        };


        /// <summary>The maximum degree of parallelism for OCR processing.</summary>
        protected int _MaxDegreeOfParallelism = Environment.ProcessorCount;



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a new instance of this class.</summary>
        public Options()
        {}


        /// <summary>Creates a new instance of this class.</summary>
        /// <param name="template">The instance to copy values from.</param>
        public Options(Options? template): this()
        {
            if(template is not null)
            {
                Languages = template.Languages;
                TessDataPath = template.TessDataPath;
                RenderDpi = template.RenderDpi;
                PreprocessForOcr = template.PreprocessForOcr;
                AlwaysOcr = template.AlwaysOcr;
                OcrFallbackMinWords = template.OcrFallbackMinWords;
                EnableOcrDiagnostics = template.EnableOcrDiagnostics;
                MinNativeLetters = template.MinNativeLetters;
                MaxDegreeOfParallelism = template.MaxDegreeOfParallelism;
                Mode = template.Mode;
                TableFormat = template.TableFormat;
                FilterGarbageLines = template.FilterGarbageLines;
                ScoreWords = new HashSet<string>(template.ScoreWords, StringComparer.OrdinalIgnoreCase);
            }
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private static methods                                                                                       //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the default path for Tesseract data.</summary>
        /// <returns>Returns the default Tesseract data path.</returns>
        private static string _GetDefaultTessData()
        {
            string? env = Environment.GetEnvironmentVariable("TESSDATA_PREFIX");
            if(!string.IsNullOrWhiteSpace(env)) return env;
            
            return Path.Combine(AppContext.BaseDirectory, "tessdata");
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Gets or sets the languages for OCR.</summary>
        public string Languages 
        {
            get; set;
        } = "deu+eng";


        /// <summary>Gets or sets the path to the tessdata directory containing the .traineddata files.</summary>
        /// <remarks>Order of precedence: explicitly set > environment variable TESSDATA_PREFIX > "tessdata" next to the application</remarks>
        public string TessDataPath
        {
            get; set;
        } = _GetDefaultTessData();
              

        /// <summary>Gets or sets the render DPI for OCR pages.</summary>
        public int RenderDpi
        {
            get; set;
        } = 300;


        /// <summary>Gets or sets a value indicating whether to preprocess/binarize images for OCR.</summary>
        public bool PreprocessForOcr
        {
            get; set;
        } = true;


        /// <summary>Gets or sets a value indicating whether to always perform OCR, even if a text layer is present.</summary>
        public bool AlwaysOcr
        {
            get; set;
        } = false;


        /// <summary>Gets or sets the minimum number of words for OCR fallback.</summary>
        public int OcrFallbackMinWords
        {
            get; set;
        } = 10;


        /// <summary>Gets or sets a value indicating whether to enable OCR diagnostics.</summary>
        public bool EnableOcrDiagnostics
        {
            get; set;
        } = false;


        /// <summary>Gets or sets the minimum number of native letters for OCR fallback.</summary>
        public int MinNativeLetters
        {
            get; set;
        } = 25;


        /// <summary>Gets or sets the maximum degree of parallelism for OCR processing.</summary>
        public int MaxDegreeOfParallelism 
        { 
            get { return _MaxDegreeOfParallelism; }
            set { _MaxDegreeOfParallelism = Math.Max(1, value); }
        }


        /// <summary>Gets or sets the extraction mode for the PDF text extraction process.</summary>
        public Mode Mode
        {
            get; set;
        } = Mode.STRUCTURED_TABLES;


        /// <summary>Gets or sets the output format for recognized tables in StructuredTables mode.</summary>
        public TableFormat TableFormat
        {
            get; set;
        } = TableFormat.MARKDOWN;


        /// <summary>Gets or sets a value indicating whether to filter out garbage lines from the extracted text.</summary>
        public bool FilterGarbageLines 
        {
            get; set;
        } = true;


        /// <summary>Gets or sets the list of words to score for relevance in the extracted text.</summary>
        public virtual IEnumerable<string> ScoreWords
        {
            get {  return _ScoreWords; }
            set
            {
                if(value is HashSet<string> h)
                {
                    _ScoreWords = h;
                }
                else { _ScoreWords = new HashSet<string>(value, StringComparer.OrdinalIgnoreCase); }
            }
        }
    }
}
