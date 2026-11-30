# Third-party notices

KumikoUI is released under the MIT license (see `LICENSE`). The NuGet packages (`KumikoUI.Core`, `KumikoUI.SkiaSharp`, `KumikoUI.Maui`, `KumikoUI.Uno`) contain no third-party fonts or other bundled third-party files. Source code ported from other projects is listed in [Ported source code](#ported-source-code).

## Fonts

The repository's sample apps (`samples/SampleApp.Maui` and `samples/SampleApp.Uno`) and the tests that embed one of the fonts redistribute the fonts below. They live in `samples/Shared/Fonts`, next to the full license text of each.

| Font | Files | Copyright | License | License text |
| --- | --- | --- | --- | --- |
| Open Sans 1.10 | `OpenSans-Regular.ttf`, `OpenSans-Semibold.ttf` | Digitized data copyright 2010-2011, Google Corporation | Apache License 2.0 | `samples/Shared/Fonts/LICENSE-OpenSans-Apache-2.0.txt` |
| Material Icons | `MaterialIcons-Regular.ttf` | Copyright 2018 Google, Inc. | Apache License 2.0 | `samples/Shared/Fonts/LICENSE-MaterialIcons-Apache-2.0.txt` |
| Noto Sans JP 2.004 | `NotoSansJP-Regular.ttf` | Copyright 2014-2021 Adobe (http://www.adobe.com/), with Reserved Font Name 'Source' | SIL Open Font License 1.1 | `samples/Shared/Fonts/OFL-NotoSansJP.txt` |

Sources of the license texts:

- Material Icons: `LICENSE` of https://github.com/google/material-design-icons (Apache License 2.0). The Open Sans file is the same standard Apache License 2.0 text under the notice the font's own name table carries ("Licensed under the Apache License, Version 2.0").
- Noto Sans JP: `ofl/notosansjp/OFL.txt` of https://github.com/google/fonts.

The fonts are unmodified. The Open Font License covers the font software as distributed; text rendered with it is not subject to it.

## Ported source code

Source code copied or adapted from another project keeps that project's copyright and license notice. It is listed here, one row per ported file or area, in the pull request that ports it.

### Broadside

[Broadside](https://github.com/michaelstonis/Broadside) is a .NET PDF library by the KumikoUI maintainer. It is a separate project with a different copyright holder (Michael Stonis; KumikoUI's is Eight-Bot, Inc.), so code ported from it is recorded even though both are MIT licensed. Its license:

```text
MIT License

Copyright (c) 2026 Michael Stonis

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

| KumikoUI file or area | Broadside source (path at commit) | Ported in | Changes |
| --- | --- | --- | --- |
| (none yet) | | | |
