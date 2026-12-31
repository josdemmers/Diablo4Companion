This page explains some of the settings you can use to improve the performance of the app.

## Process priority

Under settings there is a toggle you can enable to use "High process priority".

<img src="https://raw.githubusercontent.com/josdemmers/Diablo4Companion/refs/heads/master/readme/wiki-performance-001.png" height="300">

This will temporarily run the app with high process priority. When you stop viewing items the app will automatically set the process priority back after 30 seconds.

It will reduce the processing time by 30%-40% depending on your cpu.

## Item types

Processing OCR is heavy on the cpu, this can be reduced by making area containing the item type details smaller.

<img src="https://raw.githubusercontent.com/josdemmers/Diablo4Companion/refs/heads/master/readme/wiki-performance-002.png" height="300">

<img src="https://raw.githubusercontent.com/josdemmers/Diablo4Companion/refs/heads/master/readme/wiki-performance-003.png" height="300">

The best "Type Area Offset (Right)" that works for you depends on the resolution you use. The example here works for 1440p.
- Type Area Offset (Left): 10
- Type Area Offset (Right): 150

Make sure there is a big enough white border left around the text otherwise OCR is not able to read the text correctly. Also test it for multiple items to make sure you don't accidently cut-off part of the item type.