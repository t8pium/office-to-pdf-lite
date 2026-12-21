"""Generate synthetic documents and assert basic PDF content, not visual fidelity."""
import argparse
from pathlib import Path
from docx import Document
from openpyxl import Workbook
from pptx import Presentation
from pptx.util import Inches, Pt
from pypdf import PdfReader

def generate(root):
    root.mkdir(parents=True, exist_ok=True)
    deck = Presentation()
    for i, token in enumerate(("TOPIUM PRESENTATION", "TOPIUM HIDDEN SLIDE")):
        slide = deck.slides.add_slide(deck.slide_layouts[6])
        box = slide.shapes.add_textbox(Inches(1), Inches(1), Inches(8), Inches(1))
        run = box.text_frame.paragraphs[0].add_run()
        run.text = token
        run.font.name = "Arial"
        run.font.size = Pt(28)
        if i == 1:
            slide._element.set("show", "0")
    deck.save(root / "presentation test.pptx")
    doc = Document()
    doc.add_paragraph("TOPIUM WORD DOCUMENT", style="Normal")
    doc.add_table(rows=1, cols=2).rows[0].cells[0].text = "Table value"
    doc.save(root / "word test.docx")
    book = Workbook()
    sheet = book.active
    sheet.title = "Visible"
    sheet["A1"] = "TOPIUM EXCEL WORKBOOK"
    sheet.column_dimensions["A"].width = 40
    hidden = book.create_sheet("Hidden")
    hidden["A1"] = "TOPIUM HIDDEN SHEET"
    hidden.sheet_state = "hidden"
    book.save(root / "spreadsheet test.xlsx")

def verify(root):
    expected = {
        "presentation test.pdf": (2, ["TOPIUM PRESENTATION", "TOPIUM HIDDEN SLIDE"], []),
        "word test.pdf": (1, ["TOPIUM WORD DOCUMENT", "Table value"], []),
        "spreadsheet test.pdf": (1, ["TOPIUM EXCEL WORKBOOK"], ["TOPIUM HIDDEN SHEET"]),
    }
    for filename, (count, required, forbidden) in expected.items():
        reader = PdfReader(root / filename)
        assert len(reader.pages) == count, (filename, len(reader.pages), count)
        text = " ".join(" ".join((page.extract_text() or "").split()) for page in reader.pages)
        for token in required:
            assert token in text, (filename, "missing", token, text)
        for token in forbidden:
            assert token not in text, (filename, "unexpected", token)
        print(f"PDF CONTENT PASS: {filename} ({count} page(s), expected markers)")

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["generate", "verify"])
    parser.add_argument("folder", type=Path)
    args = parser.parse_args()
    {"generate": generate, "verify": verify}[args.mode](args.folder)
