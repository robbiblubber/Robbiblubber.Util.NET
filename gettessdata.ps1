$dir = "tessdata"; New-Item -ItemType Directory -Force $dir | Out-Null
foreach ($l in "deu","eng","osd") {
  Invoke-WebRequest "https://github.com/tesseract-ocr/tessdata_fast/raw/main/$l.traineddata" `
    -OutFile "$dir/$l.traineddata"
}