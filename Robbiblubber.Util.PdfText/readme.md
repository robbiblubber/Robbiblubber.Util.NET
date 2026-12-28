# PDF Text Library

General-purpose PDF text extraction with automatic OCR fallback for scanned
pages, for .NET 10.

[![NuGet](https://img.shields.io/nuget/v/Robbiblubber.Util.PdfText)](https://www.nuget.org/packages/Robbiblubber.Util.PdfText)
[![Downloads](https://img.shields.io/nuget/dt/Robbiblubber.Util.PdfText)](https://www.nuget.org/packages/Robbiblubber.Util.PdfText)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/robbiblubber/Robbiblubber.Util.NET/blob/master/Robbiblubber.Util.PdfText/license.txt)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

```
dotnet add package Robbiblubber.Util.PdfText
```

```csharp
using Robbiblubber.Util.PdfText;

using PdfTextExtractor extractor = new();
PdfTextExtractor.Result result = await extractor.GetResultAsync("example.pdf");

Console.WriteLine(result.Text);
```

**Contents:** [PdfTextExtractor](#pdftextextractor) · [Related packages](#related-packages)


## Overview

The robbiblubber.org PDF Text Library provides utilities for working with PDF
documents. Its primary component is the `PdfTextExtractor`, which offers
general-purpose PDF text extraction with optional OCR support.

Its main features include:

- Native text extraction using PdfPig.
- Automatic OCR fallback using Tesseract for scanned pages.
- Optional table reconstruction in Markdown or TSV format.
- Automatic orientation detection and OCR preprocessing.
- Parallel page processing for improved performance.

The library depends on Tesseract; applications using OCR should reference the
Tesseract NuGet package directly, so that the native runtime binaries are
copied to the output directory.

## PdfTextExtractor

PdfTextExtractor is a class for extracting text from PDF documents. It provides general-purpose text extraction
that is intended to be a good compromise between accuracy and performance and is based upon availabe open-source
libraries.

The library builds upon the following packages:
- Docnet.Core: https://www.nuget.org/packages/Docnet.Core
- PdfPig: https://www.nuget.org/packages/PdfPig
- Tesseract: https://www.nuget.org/packages/Tesseract


### Tesseract data

Tesseract requires language data files to perform OCR. These files can be downloaded from the Tesseract GitHub
repository: https://github.com/tesseract-ocr/
Place them in the directory "tessdata" next to the application. Besides the languages, the file "osd.traineddata" is
required for orientation detection. The files are checked when a PdfTextExtractor is created; if one is missing, the
constructor throws a FileNotFoundException, even if no page needs OCR.
There is a configuration option to specify a custom path for the Tesseract data files if needed.


### Configuration definition

The PdfTextExtractor.Options class defines the configuration options for the PdfTextExtractor. The following
options are available:
- Languages: The language codes for OCR, separated by "+". The default is "deu+eng" (German and English). The language
  codes should correspond to the Tesseract data files available in the "tessdata" directory.
- TessDataPath: The path to the Tesseract data files. If not specified, it defaults to the current value of
  the TESSDATA_PREFIX environment variable or the "tessdata" directory next to the application.
- RenderDpi: The DPI to use when rendering PDF pages for OCR. The default is 300 DPI. Higher DPI can improve
  OCR accuracy but may increase processing time and memory usage.
- PreprocessForOcr: A boolean option to enable or disable preprocessing of images for OCR. When enabled, it
  applies image processing techniques to enhance the quality of the images before performing OCR, which can
  improve accuracy. The default is true.
- AlwaysOcr: A boolean option to force OCR on all pages, regardless of whether text extraction was successful.
  When enabled, it performs OCR on all pages, which can be useful for documents that contain a mix of text and
  images or for documents where text extraction may not be reliable. The default is false.
- OcrFallbackMinWords: The minimum number of words required for text extraction to be considered successful.
  If extracted text contains fewer words than this threshold, OCR will be performed on the page. Default is 10.
- EnableOcrDiagnostics: Allows OCR to output diagnostic information to stderr. Default is false.
- MinNativeLetters: The minimum number of letters required for text extraction to be considered successful.
  If extracted text contains fewer letters than this threshold, OCR will be performed on the page. Default is 25.
- MaxDegreeOfParallelism: The maximum number of concurrent threads to use for processing PDF pages. The default
  corresponds to the number of logical processors on the system. Adjusting this value can help optimize
  performance and resource utilization.
- Mode: The Text extraction mode that mainly determines how tables are represented in the extracted text. Using
  Mode.STRUCTURED_TABLES results in a table representation that is more suitable for further processing, while 
  Mode.LAYOUT_TEXT typically results in a more human-readable output. The default is STRUCTURED_TABLES.
- TableFormat: The format to use for representing tables in the extracted text. TableFormat.MARKDOWN will
  render tables in Markdown format, TableFormat.TSV will render tables in TSV format. The default is MARKDOWN.
- FilterGarbageLines: A boolean option to enable or disable filtering of lines that are likely to be garbage.
  When enabled, it applies heuristics to identify and remove lines that are unlikely to contain meaningful text,
  which can help improve the quality of the extracted text. The default is true.
- ScoreWords: A list of words used to identify valid text. This is used for a more confident orientation detection.
  The default contains common words in English and German. ScoreWords should be set if other languages are used.


### Container/Linux distribution

A sample Dockerfile is included in the repository to demonstrate how to create a container image for Linux environments.
See: https://bitbucket.org/robbiblubber/robbiblubber.util.pdftext.net/src/master/Robbiblubber.Util.PdfText.Cli/Dockerfile


### Example

```csharp
using Robbiblubber.Util.PdfText;

PdfTextExtractor.Options options = new()
{
    Languages = "eng+deu",
    Mode = PdfTextExtractor.Mode.STRUCTURED_TABLES
};

using PdfTextExtractor extractor = new(options);

PdfTextExtractor.Result result = await extractor.GetResultAsync("example.pdf");

Console.WriteLine(result.Text);

foreach(PdfTextExtractor.ResultPage page in result.LowConfidence())
{
    Console.WriteLine($"Warning: Page {page.PageNumber} has low OCR confidence.");
}
```


## Related packages

| Library | Purpose |
|---------|---------|
| [`Robbiblubber.Util.ConsoleToolkit`](https://www.nuget.org/packages/Robbiblubber.Util.ConsoleToolkit) | Progress bar and spinner for console applications |
| [`Robbiblubber.Util.FileStorageAdapters`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters) | Common API for file-oriented storage systems |
| [`Robbiblubber.Util.FileStorageAdapters.LocalFileSystem`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.LocalFileSystem) | Local file system adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Ftp`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ftp) | FTP and FTPS adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Ssh`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.Ssh) | SSH and SFTP adapters |
| [`Robbiblubber.Util.FileStorageAdapters.SharePoint`](https://www.nuget.org/packages/Robbiblubber.Util.FileStorageAdapters.SharePoint) | SharePoint Online adapter |
| [`Robbiblubber.Util.FileStorageAdapters.Shell`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.FileStorageAdapters.Shell) | Universal shell (`rush`) for file storage adapters |
| [`Robbiblubber.Util.PdfText`](https://www.nuget.org/packages/Robbiblubber.Util.PdfText) | PDF text extraction with OCR support (this library) |
| [`Robbiblubber.Util.PdfText.Cli`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.PdfText.Cli) | Command-line tool (`xpdf`) for PDF text extraction |
| [`Robbiblubber.Util.LanguageModels`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels) | Language model configuration, chat clients and model testing |
| [`Robbiblubber.Util.LanguageModels.Controls`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls) | Language model dialogs for Windows Forms |
| [`Robbiblubber.Util.LanguageModels.Controls.Eto`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LanguageModels.Controls.Eto) | Language model dialogs for Eto.Forms |
| [`Robbiblubber.Util.LocalOllama`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.LocalOllama) | Connection to a local Ollama server |


## License

[MIT](https://github.com/robbiblubber/Robbiblubber.Util.NET/blob/master/Robbiblubber.Util.PdfText/license.txt)

