namespace Robbiblubber.Util.PdfText;

using System.Collections.Concurrent;

using Docnet.Core;
using Docnet.Core.Converters;
using Docnet.Core.Models;
using Docnet.Core.Readers;

using Tesseract;

using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
using UglyToad.PdfPig.Fonts;

using CPage = UglyToad.PdfPig.Content.Page;
using OPage = Tesseract.Page;



/// <summary>This class provides functionality to extract text from PDF documents.</summary>
public partial class PdfTextExtractor: IDisposable
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected static members                                                                                         //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Serializes access to Docnet/PDFium, which is not thread-safe.</summary>
    /// <remarks>Static, because the underlying PDFium instance is process-global.</remarks>
    protected static readonly object _RenderLock = new();



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected members                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Options for PDF text extraction.</summary>
    protected readonly Options _Options;

    /// <summary>A pool of Tesseract OCR engines for parallel processing.</summary>
    protected readonly _TesseractEnginePool _EnginePool;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // constructors                                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>Creates a new instance of this class.</summary>
    /// <param name="options">Options for PDF text extraction.</param>
    public PdfTextExtractor(Options? options = null)
    {
        _Options = new(options);
        _EnsureTessData(_Options.TessDataPath, _Options.Languages);

        _EnginePool = new(Math.Max(1, _Options.MaxDegreeOfParallelism), () =>
        {
            TesseractEngine eng = new(_Options.TessDataPath, _Options.Languages, EngineMode.Default) { DefaultPageSegMode = PageSegMode.AutoOsd };
            if(!_Options.EnableOcrDiagnostics) { eng.SetVariable("debug_file", OperatingSystem.IsWindows() ? "NUL" : "/dev/null"); }

            return eng;
        });
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public static methods                                                                                            //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Extracts text from a PDF file specified as a byte array and writes it to an output file.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="fileName">The name of the output file.</param>
    /// <param name="options">Options for PDF text extraction.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public static async Task ExtractToFileAsync(string path, string fileName, Options? options, CancellationToken ct = default)
    {
        using PdfTextExtractor extractor = new(options);
        await extractor.WriteToFileAsync(path, fileName, ct);
    }


    /// <summary>Extracts text from a PDF file specified as a byte array and writes it to an output file.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="fileName">The name of the output file.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public static async Task ExtractToFileAsync(string path, string fileName, CancellationToken ct = default)
    {
        await ExtractToFileAsync(path, fileName, null, ct);
    }


    /// <summary>Extracts text from a PDF file specified by its path.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="options">Options for PDF text extraction.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the extracted text.</returns>
    public static async Task<string> ExtractTextAsync(string path, Options? options, CancellationToken ct = default)
    {
        using PdfTextExtractor extractor = new(options);
        return await extractor.GetTextAsync(path, ct);
    }


    /// <summary>Extracts text from a PDF file specified by its path.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the extracted text.</returns>
    public static async Task<string> ExtractTextAsync(string path, CancellationToken ct = default)
    {
        return await ExtractTextAsync(path, null, ct);
    }


    /// <summary>Extracts a text result from a PDF file specified by its path.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="options">Options for PDF text extraction.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the extracted text.</returns>
    public static async Task<Result> ExtractResultAsync(string path, Options? options, CancellationToken ct = default)
    {
        using PdfTextExtractor extractor = new(options);
        return await extractor.GetResultAsync(path, ct);
    }


    /// <summary>Extracts a text result from a PDF file specified by its path.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the extracted text.</returns>
    public static async Task<Result> ExtractResultAsync(string path, CancellationToken ct = default)
    {
        return await ExtractResultAsync(path, null, ct);
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                   //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Extracts text from a PDF file and writes it to an output file.</summary>
    /// <param name="pdfBytes">The PDF file as a byte array.</param>
    /// <param name="fileName">The name of the output file.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task WriteToFileAsync(byte[] pdfBytes, string fileName, CancellationToken ct)
    {
        string text = await GetTextAsync(pdfBytes, ct);
        await File.WriteAllTextAsync(fileName, text, ct);
    }


    /// <summary>Extracts text from a PDF file and writes it to an output file.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="fileName">The name of the output file.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public virtual async Task WriteToFileAsync(string path, string fileName, CancellationToken ct)
    {
        await WriteToFileAsync(await File.ReadAllBytesAsync(path, ct), fileName, ct);
    }


    /// <summary>Gets the result of PDF text extraction for the specified file.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the extracted text.</returns>
    public virtual async Task<string> GetTextAsync(string path, CancellationToken ct = default)
    {
        return await GetTextAsync(await File.ReadAllBytesAsync(path, ct), ct);
    }


    /// <summary>Gets the result of PDF text extraction for the specified PDF bytes.</summary>
    /// <param name="pdfBytes">The PDF file as a byte array.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the extracted text.</returns>
    public virtual async Task<string> GetTextAsync(byte[] pdfBytes, CancellationToken ct = default)
    {
        Result rval = await GetResultAsync(pdfBytes, ct);
        return rval.Text;
    }


    /// <summary>Gets the result of PDF text extraction for the specified file.</summary>
    /// <param name="path">The path to the PDF file.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the extraction result.</returns>
    public virtual async Task<Result> GetResultAsync(string path, CancellationToken ct = default)
    {
        return await GetResultAsync(await File.ReadAllBytesAsync(path, ct), ct);
    }


    /// <summary>Gets the result of PDF text extraction for the specified PDF bytes.</summary>
    /// <param name="pdfBytes">The PDF file as a byte array.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the extraction result.</returns>
    public virtual async Task<Result> GetResultAsync(byte[] pdfBytes, CancellationToken ct = default)
    {
        ConcurrentDictionary<int, string> nativePages = new();
        List<int> ocrPageNumbers = new();

        using(PdfDocument doc = PdfDocument.Open(pdfBytes))
        {
            for(int pageNumber = 1; pageNumber <= doc.NumberOfPages; pageNumber++)
            {
                ct.ThrowIfCancellationRequested();

                if(_Options.AlwaysOcr) { ocrPageNumbers.Add(pageNumber); continue; }

                try
                {
                    CPage page = doc.GetPage(pageNumber);

                    if(_HasUsableTextLayer(page))
                    {
                        nativePages[pageNumber] = _ExtractNativeText(page);
                    }
                    else { ocrPageNumbers.Add(pageNumber); }
                }
                catch(InvalidFontFormatException) { ocrPageNumbers.Add(pageNumber); }
            }
        }

        ConcurrentDictionary<int, (string Text, float Confidence)> ocrResults = new();

        await Parallel.ForEachAsync(
            ocrPageNumbers,
            new ParallelOptions() { MaxDegreeOfParallelism = _Options.MaxDegreeOfParallelism, CancellationToken = ct, },
            (pageNumber, token) =>
            {
                byte[] bgra; int width, height;

                lock(_RenderLock)
                {
                    token.ThrowIfCancellationRequested();
                    (bgra, width, height) = _RenderPageForOcr(pdfBytes, pageNumber - 1);
                }
                ocrResults[pageNumber] = RunOcr(bgra, width, height, pageNumber);

                return ValueTask.CompletedTask;
            });

        int totalPages = nativePages.Count + ocrResults.Count;
        List<ResultPage> pages = new(totalPages);

        for(int i = 1; i <= totalPages; i++)
        {
            if(nativePages.TryGetValue(i, out string? nativeText))
            {
                pages.Add(new(i, nativeText, PageSource.NATIVE, null));
            }
            else if(ocrResults.TryGetValue(i, out (string Text, float Confidence) ocr))
            {
                pages.Add(new(i, _Clean(ocr.Text), PageSource.OCR, ocr.Confidence));
            }
        }

        return new(pages);
    }

    

    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected methods                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Optionally cleans the extracted text using a noise filter, based on the configured options.</summary>
    /// <param name="text">The text to clean.</param>
    /// <returns>Returns the cleaned text if filtering is enabled; otherwise, the original text.</returns>
    protected virtual string _Clean(string text)
    {
        return (_Options.FilterGarbageLines ? _NoiseFilter.Clean(text) : text);
    }


    /// <summary>Determines whether the given PDF page has a usable text layer for extraction.</summary>
    /// <param name="page">The PDF page to evaluate.</param>
    /// <returns>Returns TRUE if the page has a usable text layer; otherwise, FALSE.</returns>
    protected virtual bool _HasUsableTextLayer(CPage page)
    {
        if(_Options.AlwaysOcr) {  return false; }
        if(page.Letters.Count < _Options.MinNativeLetters) { return false; }

        List<string> tokens = NearestNeighbourWordExtractor.Instance.GetWords(page.Letters).Select(m => m.Text).Where(m => !string.IsNullOrWhiteSpace(m)).ToList();

        return _TextQuality.LooksUsable(tokens);
    }


    /// <summary>Extracts text from a PDF page using its native text layer, if available.</summary>
    /// <param name="page">The PDF page to extract text from.</param>
    /// <returns>Returns the extracted text.</returns>
    protected virtual string _ExtractNativeText(CPage page)
    {
        IEnumerable<Word> words = NearestNeighbourWordExtractor.Instance.GetWords(page.Letters);
        List<_PositionedText> positioned = words.Select(m => new _PositionedText(m.Text, m.BoundingBox.Left, m.BoundingBox.Right, m.BoundingBox.Bottom, m.BoundingBox.Top))
                                                .Where(m => !string.IsNullOrWhiteSpace(m.Text)).ToList();

        if(positioned.Count == 0) { return string.Empty; }

        double charWidth = _LineLayout.EstimateCharWidth(positioned);
        double lineHeight = _LineLayout.EstimateLineHeight(positioned);
        if(charWidth <= 0) charWidth = 1;
        if(lineHeight <= 0) lineHeight = 1;

        List<List<_PositionedText>> blocks = _PageSegmenter.Segment(positioned, charWidth, lineHeight);

        IEnumerable<string> parts = blocks.Select(m => _Options.Mode == Mode.STRUCTURED_TABLES ? _TableExtractor.Extract(m, _Options.TableFormat) : _LayoutTextRenderer.Render(m))
                                          .Where(m => !string.IsNullOrWhiteSpace(m));

        return string.Join("\n\n", parts);
    }


    /// <summary>Renders a PDF page as a BGRA image for OCR processing, applying optional preprocessing steps based on the configured options.</summary>
    /// <param name="pdfBytes">The PDF file as a byte array.</param>
    /// <param name="zeroBasedPageIndex">The zero-based index of the page to render.</param>
    /// <returns>Returns a tuple containing the BGRA image bytes, width, and height of the rendered page.</returns>
    /// <remarks>Not thread-safe: callers must serialize this via <see cref="_RenderLock"/>.</remarks>
    protected virtual (byte[] Bgra, int Width, int Height) _RenderPageForOcr(byte[] pdfBytes, int zeroBasedPageIndex)
    {
        double scaling = _Options.RenderDpi / 72.0;

        using IDocReader docReader = DocLib.Instance.GetDocReader(pdfBytes, new PageDimensions(scaling));
        using IPageReader pageReader = docReader.GetPageReader(zeroBasedPageIndex);

        int width = pageReader.GetPageWidth();
        int height = pageReader.GetPageHeight();        
        byte[]? raw = pageReader.GetImage(new NaiveTransparencyRemover(255, 255, 255));

        if(_Options.PreprocessForOcr) { _ImagePreprocessor.BinarizeOtsu(raw, width, height); }

        return (raw, width, height);
    }


    /// <summary>Performs OCR on the given BGRA image bytes using a Tesseract engine from the pool.</summary>
    /// <param name="bgra">The BGRA image bytes to perform OCR on.</param>
    /// <param name="width">The width of the image.</param>
    /// <param name="height">The height of the image.</param>
    /// <param name="pageNumber">The page number being processed (for debugging purposes).</param>
    /// <returns>Returns a tuple containing the extracted text and the confidence score of the OCR result.</returns>
    protected virtual (string Text, float Confidence) RunOcr(byte[] bgra, int width, int height, int pageNumber)
    {
        TesseractEngine engine = _EnginePool.Rent();

        try
        {
            byte[] bmp0 = _BmpEncoder.Encode(bgra, width, height, _Options.RenderDpi);
            (string Text, float Confidence) best = Process(engine, bmp0, PageSegMode.AutoOsd);
            int bestScore = _OcrTextScore.RealWordCount(best.Text, _Options);

            if(bestScore < _Options.OcrFallbackMinWords)
            {
                for(int i = 0; i < 4; i++)
                {
                    var (rb, rw, rh) = _ImagePreprocessor.Rotate(bgra, width, height, i);
                    byte[] bmp = _BmpEncoder.Encode(rb, rw, rh, _Options.RenderDpi);
                    (string Text, float Confidence) cand = Process(engine, bmp, PageSegMode.Auto);
                    
                    int score = _OcrTextScore.RealWordCount(cand.Text, _Options);

                    if((score > bestScore) || (score == bestScore && cand.Confidence > best.Confidence))
                    {
                        best = cand; bestScore = score;
                    }
                }
            }

            return best;
        }
        finally { _EnginePool.Return(engine); }
    }


    /// <summary>Performs OCR on the given BMP image bytes using the specified Tesseract engine and page segmentation mode.</summary>
    /// <param name="engine">The Tesseract engine to use for OCR.</param>
    /// <param name="bmpBytes">The BMP image bytes to perform OCR on.</param>
    /// <param name="mode">The page segmentation mode to use.</param>
    /// <returns>Returns a tuple containing the extracted text and the confidence score of the OCR result.</returns>
    private static (string Text, float Confidence) Process(TesseractEngine engine, byte[] bmpBytes, PageSegMode mode)
    {
        using Pix pix = Pix.LoadFromMemory(bmpBytes);
        using OPage page = engine.Process(pix, mode);

        return (page.GetText().TrimEnd(), page.GetMeanConfidence());
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected static methods                                                                                         //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Ensures that the required Tesseract language data files are present in the specified path.</summary>
    /// <param name="path">The path to the Tesseract language data files.</param>
    /// <param name="languages">The languages to check for, separated by '+'.</param>
    private static void _EnsureTessData(string path, string languages)
    {
        IEnumerable<string> needed = languages.Split('+', StringSplitOptions.RemoveEmptyEntries).Select(m => m.Trim()).Append("osd").Distinct();
        List<string> missing = needed.Where(m => !File.Exists(Path.Combine(path, m + ".traineddata"))).ToList();

        if(missing.Count > 0) { throw new FileNotFoundException($"Tesseract language files missing in '{Path.GetFullPath(path)}': " + 
                                                                   string.Join(", ", missing.Select(m => m + ".traineddata")) + ". " +
                                                                  "Either set TessDataPath/TESSDATA_PREFIX correctly or place the files there."); }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [interface] IDisposable                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Releases all resources used by the instance.</summary>
    public void Dispose()
    {
        _EnginePool.Dispose();
        GC.SuppressFinalize(this);
    }
}