
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY . .

RUN dotnet publish "Robbiblubber.Util.PdfText.Cli/Robbiblubber.Util.PdfText.Cli.csproj" \
        -c "$BUILD_CONFIGURATION" -f net8.0 -o /app/publish /p:UseAppHost=false


FROM mcr.microsoft.com/dotnet/runtime:8.0 AS final

RUN apt-get update \
    && apt-get install -y --no-install-recommends tesseract-ocr \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

RUN set -eux; \
    arch="$(dirname "$(ldconfig -p | awk '/libtesseract\.so/{print $NF; exit}')")"; \
    lept="$(find "$arch" \( -name 'liblept.so.*' -o -name 'libleptonica.so.*' \) | sort | head -n1)"; \
    tess="$(find "$arch" -name 'libtesseract.so.*' | sort | head -n1)"; \
    [ -n "$lept" ] && [ -n "$tess" ] || { echo "ERROR: System-libs not found."; exit 1; }; \
    for dll in /app/x64/*.dll; do \
        [ -e "$dll" ] || continue; \
        base="$(basename "$dll" .dll)"; \
        case "$base" in \
            *lept*)      target="$lept" ;; \
            *tesseract*) target="$tess" ;; \
            *)           continue ;; \
        esac; \
        so="lib${base}.so"; \
        ln -sf "$target" "/app/x64/${so}"; \
        ln -sf "$target" "/app/${so}"; \
        ln -sf "$target" "$arch/${so}"; \
    done; \
    ln -sf "$(find / -name 'libdl.so.2' 2>/dev/null | head -n1)" "$arch/libdl.so"; \
    ln -sf "$(find / -name 'libpthread.so.0' 2>/dev/null | head -n1)" "$arch/libpthread.so"; \
    ldconfig

RUN test -f /app/tessdata/eng.traineddata && test -f /app/tessdata/osd.traineddata \
    || (echo "ERROR: missing /app/tessdata/*.traineddata." && exit 1)

RUN printf '#!/bin/sh\nexec dotnet /app/xpdf.dll "$@"\n' > /usr/local/bin/xpdf \
&& chmod +x /usr/local/bin/xpdf

WORKDIR /data
CMD ["bash"]
