# Office to PDF Lite

[Preview release v0.1.0](https://github.com/t8pium/office-to-pdf-lite/releases/tag/v0.1.0-preview) · [Windows test run](https://github.com/t8pium/office-to-pdf-lite/actions/runs/50811305530)

A small, on-demand Windows launcher that converts a PowerPoint, Word or Excel document into a neighboring PDF with [office2pdf](https://github.com/developer0hye/office2pdf), then opens that PDF in [SumatraPDF](https://www.sumatrapdfreader.org/).

**Open document → convert locally → create PDF → launch reader.** No full Office suite, background watcher, service or scheduled task.

The original PPTX-only predecessor was developed for TOPIUM's own low-resource Windows laptop and successfully tested by its user on a disposable presentation. This expanded version is a separate tool; see the CI status and testing limitations below.

## Install (Windows 11 x64)

1. Install [SumatraPDF](https://www.sumatrapdfreader.org/download-free-pdf-viewer).
2. Download the Windows x86-64 MSVC package of [office2pdf v0.12.1](https://github.com/developer0hye/office2pdf/releases/tag/v0.12.1); extract the official `office2pdf.exe` beside `Install.cmd` in this repository's extracted source or release package. The engine and viewer are not bundled here.
3. Run `Install.cmd`. It installs into `%LOCALAPPDATA%\OfficeToPdfLite` without administrator privileges. Source installs compile using Windows' .NET Framework C# compiler; release packages may contain the compiled wrapper.
4. Test **disposable** .pptx, .docx and .xlsx copies with File Explorer → Open with → Choose another app → select `OfficeToPdf.exe` in the installation folder → Just once.
5. If the PDF is correct for your files, optionally repeat and select Always for each extension separately. Windows controls file associations; the installer does not modify them.
6. For a portable/custom Sumatra install, put its absolute executable path in a plain text file named `sumatra-path.txt` inside the installation folder.

To uninstall, change your default apps in Windows Settings first, then run `Uninstall.cmd` from the installation folder. To update, uninstall this version and install the replacement; recycling is disabled after a fresh install.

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

The next preview adds stronger PDF-copy verification and additional synthetic safety tests. Its release is gated on real office2pdf v0.12.1 conversions of generated PowerPoint, Word and Excel documents; the tests check original bytes, extracted PDF text and page counts with a fake viewer. A successful smoke test is not a guarantee of layout fidelity or actual Sumatra/Recycle Bin behavior. The preview publishes SHA-256 checksums and sample documents only after both test jobs pass.


The Windows CI workflow compiled the v0.1.0 preview wrapper and passed all 13 checks using a fake converter and viewer ([run 50811305530](https://github.com/t8pium/office-to-pdf-lite/actions/runs/50811305530)). The release contains an unsigned wrapper and setup scripts; the conversion engine and viewer must be obtained separately. Those tests check routing, preservation rules, malformed PDF rejection, conflicts, diagnostic handling, and source changes; they do **not** measure office2pdf rendering fidelity or exercise the real Windows Recycle Bin. Before enabling recycling, compare real files with their original Office rendering. No DOCX/XLSX real-engine or complex-presentation fidelity claim is made.

## License status

The wrapper source is currently published for inspection; an explicit reuse license has not yet been selected. Third-party dependencies retain their own licenses.

## Third-party software

This repository contains the wrapper, setup scripts, and synthetic test code only. It does not contain third-party executables, fonts or Office content. office2pdf and SumatraPDF are independent projects with their own licenses and notices. Obtain them directly from their official sources and read their respective terms. This is an independent project and is not affiliated with either developer.

- office2pdf: https://github.com/developer0hye/office2pdf
- SumatraPDF: https://github.com/sumatrapdfreader/sumatrapdf
