# PDF Text Command-Line Tool

The `xpdf` command-line tool extracts text from PDF documents, with automatic
OCR fallback for scanned pages. Built on .NET 10 with the
[PDF Text Library](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.PdfText).

![License: MIT](https://img.shields.io/badge/license-MIT-blue)

[Website](https://robbiblubber.org/en/projects/util/) ·
[Repository](https://github.com/robbiblubber/Robbiblubber.Util.NET) ·
[Issues](https://github.com/robbiblubber/Robbiblubber.Util.NET/issues)


## Quick start

Build and run the project:

```
dotnet run --project Robbiblubber.Util.PdfText.Cli -- input.pdf output.txt
```

```
xpdf <input.pdf> <output.txt>
```

**Contents:** [Usage](#usage) · [Tesseract data](#tesseract-data) · [Container/Linux distribution](#containerlinux-distribution) · [Related libraries](#related-libraries)


## Overview

`xpdf` reads one PDF file, extracts its text with the default options of
`PdfTextExtractor` and writes the result to a text file. A spinner shows the
progress while the document is processed. Tables are written in Markdown format.


## Usage

The tool takes exactly two arguments, the PDF file to read and the text file to
write. Without both arguments it prints its usage and ends.

```
xpdf report.pdf report.txt
```

The text file is created or replaced. Pages without extractable text are
processed with OCR. For custom languages, resolution or table formats use
`PdfTextExtractor` directly in your own application.


## Tesseract data

OCR requires Tesseract language data. Place the `.traineddata` files in a
`tessdata` directory in the working directory, or set the `TESSDATA_PREFIX`
environment variable to the directory that contains them. The data files can be
downloaded from https://github.com/tesseract-ocr/. The default languages are
English and German (`eng+deu`).


## Container/Linux distribution

The project contains a sample `Dockerfile` that shows how to create a container
image for Linux environments.


## Related libraries

| Library | Purpose |
|---------|---------|
| [`Robbiblubber.Util.PdfText`](https://www.nuget.org/packages/Robbiblubber.Util.PdfText) | PDF text extraction with OCR support |
| [`Robbiblubber.Util.PdfText.Cli`](https://github.com/robbiblubber/Robbiblubber.Util.NET/tree/master/Robbiblubber.Util.PdfText.Cli) | Command-line tool (`xpdf`) for PDF text extraction (this tool) |
| [`Robbiblubber.Util.ConsoleToolkit`](https://www.nuget.org/packages/Robbiblubber.Util.ConsoleToolkit) | Progress bar and spinner for console applications |


## License

MIT
