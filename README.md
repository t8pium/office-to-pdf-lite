# Office to PDF Lite

[Preview v0.1.2](https://github.com/t8pium/office-to-pdf-lite/releases/tag/v0.1.2-preview) · [Windows ZIP](https://github.com/t8pium/office-to-pdf-lite/releases/download/v0.1.2-preview/OfficeToPdfLite-Windows.zip) · [SHA-256](https://github.com/t8pium/office-to-pdf-lite/releases/download/v0.1.2-preview/SHA256SUMS.txt) · [Test samples](https://github.com/t8pium/office-to-pdf-lite/releases/download/v0.1.2-preview/OfficeToPdfLite-Sample-Documents.zip) · [CI](https://github.com/t8pium/office-to-pdf-lite/actions/runs/50879183647)

A small, on-demand Windows launcher that converts a PowerPoint, Word or Excel document into a neighboring PDF with [office2pdf](https://github.com/developer0hye/office2pdf), then opens that PDF in [SumatraPDF](https://www.sumatrapdfreader.org/).

**Open document → convert locally → create PDF → launch reader.** No full Office suite, background watcher, service or scheduled task.

The original PPTX-only predecessor was developed for TOPIUM's own low-resource Windows laptop and successfully tested by its user on a disposable presentation. This expanded version is a separate tool; see the CI status and testing limitations below.

## Install (Windows 11 x64)

1. Install [SumatraPDF](https://www.sumatrapdfreader.org/download-free-pdf-viewer).
2. Download the [official Windows x86-64 MSVC ZIP of office2pdf v0.12.1](https://github.com/developer0hye/office2pdf/releases/download/v0.12.1/office2pdf-v0.12.1-x86_64-pc-windows-msvc.zip); extract the official `office2pdf.exe` beside `Install.cmd` in this repository's extracted source or release package. The engine and viewer are not bundled here.
3. Run `Install.cmd`. It installs into `%LOCALAPPDATA%\OfficeToPdfLite` without administrator privileges. Source installs compile using Windows' .NET Framework C# compiler; release packages may contain the compiled wrapper.
4. Test **disposable** .pptx, .docx and .xlsx copies with File Explorer → Open with → Choose another app → select `OfficeToPdf.exe` in the installation folder → Just once.
5. If the PDF is correct for your files, optionally repeat and select Always for each extension separately. Windows controls file associations; the installer does not modify them.
6. For a portable/custom Sumatra install, put its absolute executable path in a plain text file named `sumatra-path.txt` inside the installation folder.

To uninstall, change your default apps in Windows Settings first, then run `Uninstall.cmd` from the installation folder. To update, uninstall this version and install the replacement; recycling is disabled after a fresh install.

To verify downloaded archives in PowerShell, use `Get-FileHash .\OfficeToPdfLite-Windows.zip -Algorithm SHA256` and compare with the release's SHA256SUMS.txt. The engine ZIP digest verified during CI was `244651536d53b14778ff6886517413456faafd658faead9cc968f43fc6cb08b1`.

## What happens to the original?

| Input | PDF output | Original |
| --- | --- | --- |
| PPTX | Same directory and basename; includes hidden slides | Kept by default; recycling is opt-in |
| DOCX | Same directory and basename | Always kept |
| XLSX | Same directory and basename; engine default sheet selection | Always kept |

**Do not enable automatic recycling until checking representative documents and maintaining backups.** PDF conversion is lossy. PDF output may not preserve layout, fonts, text boxes, animations, formulas, hidden worksheets or editability. A valid-looking PDF is not proof of faithful rendering.

If you explicitly want original PPTX files recycled, run `Enable PPTX recycling.cmd` and confirm. `Disable PPTX recycling.cmd` turns this behavior off.

The wrapper stages a snapshot, checks engine status and PDF signature/final end marker, verifies the copied PDF hash, copies the output without overwriting, launches the viewer, and checks for diagnostics and source changes before asking Windows to send an eligible local PPTX to the Recycle Bin. It rejects removable/network drives, reparse points in the source path and known OneDrive roots for automatic recycling.

These precautions cannot guarantee recoverability or fidelity: viewer launch is not proof of successful display, a file can change between the final hash check and recycling, not all sync roots can be recognized, and Windows Recycle Bin behavior depends on settings and available space. Do not use automatic recycling for irreplaceable files or shared/cloud folders.

## Technical design

- Native .NET Framework C# wrapper, with Windows Forms messages for errors.
- External standalone `office2pdf.exe` converts locally; no shell interpolation.
- Five-minute converter timeout, captured diagnostics, temporary files cleaned on normal exit.
- No overwrite: an existing neighboring PDF causes a refusal.
- Portable viewer path override; standard per-user and all-user Sumatra installations detected.
- No resident wrapper after conversion. Actual RAM and conversion times depend on input and both third-party programs; no comparative benchmark is claimed.

## Tests and release status

The v0.1.1 preview passed **17 synthetic checks** and **3 real-engine conversions** on a Windows runner ([run 50812924233](https://github.com/t8pium/office-to-pdf-lite/actions/runs/50812924233)). The real-engine job fetched the official v0.12.1 ZIP and verified its release SHA-256 digest. It converted generated PowerPoint (including a hidden slide), Word (including a table), and Excel (with a hidden sheet omitted) fixtures. Each original was preserved byte-for-byte, and PDF page counts and expected text passed. Sample originals and PDFs are attached to the release for inspection.

The **v0.1.2** [Windows run 50879183647](https://github.com/t8pium/office-to-pdf-lite/actions/runs/50879183647) passed the synthetic and real-engine checks again, then exercised the compiled wrapper with portable SumatraPDF 3.6.1. The exact viewer process and expected PDF command line were observed for all three file types; the hosted runner did not expose visible document windows. All three source files were preserved byte-for-byte with recycling disabled, and their generated PDFs passed the same text and page-count assertions. A unique opt-in disposable PPTX was found in the actual Windows Recycle Bin with the expected original folder. Both a copy recovered from its recycled payload and the original restored through the registered Windows shell verb matched the original SHA-256 hash.

This verifies process launch and one Recycle Bin restoration on a hosted Windows runner, not visible display or every local PC configuration. Complex formatting and comparison against Microsoft Office have not been validated. The executable remains unsigned; the engine and viewer are separate dependencies. The older [v0.1.0 test run](https://github.com/t8pium/office-to-pdf-lite/actions/runs/50811305530) passed 13 synthetic checks. No comparative performance benchmark is claimed.

## License

The TOPIUM wrapper, setup scripts and tests are licensed under the [MIT License](LICENSE). Third-party dependencies retain their own licenses and are not bundled.

## Third-party software

This repository contains the wrapper, setup scripts, and synthetic test code only. It does not contain third-party executables, fonts or Office content. office2pdf and SumatraPDF are independent projects with their own licenses and notices. Obtain them directly from their official sources and read their respective terms. This is an independent project and is not affiliated with either developer.

- office2pdf: https://github.com/developer0hye/office2pdf
- SumatraPDF: https://github.com/sumatrapdfreader/sumatrapdf
