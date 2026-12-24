"""Generates the fictional sample documents and their expected extraction results.

Every business, person, address and number here is made up. Run from the repo root:

    python3 tools/samples/make_samples.py

Requires reportlab and Pillow (pip install reportlab pillow) and the DejaVu fonts
(apt install fonts-dejavu-core), which cover Turkish characters.
"""
from __future__ import annotations

import json
import sys
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen import canvas

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "api" / "LedgerLens.Api" / "Samples"
FONT_DIR = Path("/usr/share/fonts/truetype/dejavu")

pdfmetrics.registerFont(TTFont("DejaVu", str(FONT_DIR / "DejaVuSans.ttf")))
pdfmetrics.registerFont(TTFont("DejaVu-Bold", str(FONT_DIR / "DejaVuSans-Bold.ttf")))


def money(value: Decimal) -> Decimal:
    return value.quantize(Decimal("0.01"), rounding=ROUND_HALF_UP)


def line(description: str, qty: str, unit: str) -> dict:
    q, u = Decimal(qty), Decimal(unit)
    return {"description": description, "quantity": q, "unitPrice": u, "amount": money(q * u)}


def to_json(obj):
    if isinstance(obj, Decimal):
        return float(obj)
    raise TypeError(type(obj))


def fmt(value: Decimal, decimal_sep: str = ".", thousands: str = ",") -> str:
    s = f"{value:,.2f}"
    return s.replace(",", "\x00").replace(".", decimal_sep).replace("\x00", thousands)


# --------------------------------------------------------------------------------------
# 1. English studio invoice (PDF, USD, sales tax)
# --------------------------------------------------------------------------------------
def studio_invoice() -> dict:
    items = [
        line("Brand identity workshop (half day)", "1", "650.00"),
        line("Logo design, 3 concepts and 2 revision rounds", "1", "1200.00"),
        line("Business card layout", "2", "85.00"),
        line("Social media templates (set of 10)", "1", "340.00"),
    ]
    subtotal = money(sum(i["amount"] for i in items))
    tax = money(subtotal * Decimal("0.0825"))
    total = subtotal + tax
    data = {
        "documentType": "invoice",
        "vendorName": "Bluefjord Design Studio",
        "vendorTaxId": "EIN 00-0000000",
        "vendorAddress": "418 Example Avenue, Suite 2, Springfield, ST 00001",
        "customerName": "Harbor & Pine Bakery",
        "documentNumber": "BDS-2026-0147",
        "issueDate": "2026-12-02",
        "dueDate": "2027-01-01",
        "currency": "USD",
        "lineItems": items,
        "subtotal": subtotal,
        "taxRate": Decimal("8.25"),
        "taxAmount": tax,
        "total": total,
        "paymentMethod": "Bank transfer",
    }

    c = canvas.Canvas(str(OUT / "studio-invoice.pdf"), pagesize=A4)
    c.setTitle("Invoice BDS-2026-0147 (fictional sample)")
    w, h = A4
    c.setFillColor(colors.HexColor("#1d4ed8"))
    c.rect(0, h - 38 * mm, w, 38 * mm, fill=1, stroke=0)
    c.setFillColor(colors.white)
    c.setFont("DejaVu-Bold", 22)
    c.drawString(20 * mm, h - 22 * mm, "Bluefjord Design Studio")
    c.setFont("DejaVu", 9)
    c.drawString(20 * mm, h - 29 * mm, "418 Example Avenue, Suite 2, Springfield, ST 00001  ·  hello@bluefjord.example")
    c.setFont("DejaVu-Bold", 26)
    c.drawRightString(w - 20 * mm, h - 24 * mm, "INVOICE")

    c.setFillColor(colors.black)
    y = h - 52 * mm
    c.setFont("DejaVu-Bold", 10)
    c.drawString(20 * mm, y, "Bill to")
    c.setFont("DejaVu", 10)
    c.drawString(20 * mm, y - 5 * mm, "Harbor & Pine Bakery")
    c.drawString(20 * mm, y - 10 * mm, "77 Sample Street, Rivertown, ST 00002")

    meta = [("Invoice no.", "BDS-2026-0147"), ("Issue date", "December 2, 2026"),
            ("Due date", "January 1, 2027"), ("Tax ID", "EIN 00-0000000")]
    for i, (k, v) in enumerate(meta):
        c.setFont("DejaVu-Bold", 10)
        c.drawString(120 * mm, y - i * 5 * mm, k)
        c.setFont("DejaVu", 10)
        c.drawRightString(w - 20 * mm, y - i * 5 * mm, v)

    y = h - 85 * mm
    c.setFillColor(colors.HexColor("#eff6ff"))
    c.rect(20 * mm, y - 2 * mm, w - 40 * mm, 8 * mm, fill=1, stroke=0)
    c.setFillColor(colors.black)
    c.setFont("DejaVu-Bold", 9)
    c.drawString(22 * mm, y, "Description")
    c.drawRightString(130 * mm, y, "Qty")
    c.drawRightString(158 * mm, y, "Unit price")
    c.drawRightString(w - 22 * mm, y, "Amount")
    c.setFont("DejaVu", 9)
    for item in items:
        y -= 9 * mm
        c.drawString(22 * mm, y, item["description"])
        c.drawRightString(130 * mm, y, str(item["quantity"]))
        c.drawRightString(158 * mm, y, "$" + fmt(item["unitPrice"]))
        c.drawRightString(w - 22 * mm, y, "$" + fmt(item["amount"]))
    c.line(20 * mm, y - 4 * mm, w - 20 * mm, y - 4 * mm)

    y -= 12 * mm
    for label, value, bold in [("Subtotal", subtotal, False), ("Sales tax (8.25%)", tax, False), ("Total due", total, True)]:
        c.setFont("DejaVu-Bold" if bold else "DejaVu", 11 if bold else 10)
        c.drawString(120 * mm, y, label)
        c.drawRightString(w - 22 * mm, y, "$" + fmt(value))
        y -= 7 * mm

    c.setFont("DejaVu", 8)
    c.setFillColor(colors.HexColor("#475569"))
    c.drawString(20 * mm, 30 * mm, "Payment by bank transfer within 30 days. Account details are sent separately.")
    c.drawString(20 * mm, 25 * mm, "Fictional sample document generated for a portfolio demo. Not a real business.")
    c.save()
    return data


# --------------------------------------------------------------------------------------
# 2. Turkish invoice (PDF, TRY, KDV %20)
# --------------------------------------------------------------------------------------
def turkish_invoice() -> dict:
    items = [
        line("Web sitesi bakım hizmeti (Aralık 2026)", "1", "7500.00"),
        line("Ek geliştirme saati", "6", "950.00"),
        line("Alan adı yenileme (1 yıl)", "1", "420.00"),
    ]
    subtotal = money(sum(i["amount"] for i in items))
    tax = money(subtotal * Decimal("0.20"))
    total = subtotal + tax
    data = {
        "documentType": "invoice",
        "vendorName": "Yakamoz Yazılım Danışmanlık Ltd. Şti.",
        "vendorTaxId": "VKN 0000000000",
        "vendorAddress": "Örnek Mah. Deneme Sok. No: 5, Konak / İzmir",
        "customerName": "Lavanta Kafe",
        "documentNumber": "YKM2026000000318",
        "issueDate": "2026-12-15",
        "dueDate": "2026-12-30",
        "currency": "TRY",
        "lineItems": items,
        "subtotal": subtotal,
        "taxRate": Decimal("20"),
        "taxAmount": tax,
        "total": total,
        "paymentMethod": "Havale/EFT",
    }

    c = canvas.Canvas(str(OUT / "yakamoz-fatura.pdf"), pagesize=A4)
    c.setTitle("Fatura YKM2026000000318 (uydurma örnek)")
    w, h = A4
    c.setFont("DejaVu-Bold", 15)
    c.drawString(20 * mm, h - 25 * mm, "Yakamoz Yazılım Danışmanlık Ltd. Şti.")
    c.setFont("DejaVu", 9)
    c.drawString(20 * mm, h - 31 * mm, "Örnek Mah. Deneme Sok. No: 5, Konak / İzmir")
    c.drawString(20 * mm, h - 36 * mm, "Vergi Dairesi: Örnek VD  ·  VKN: 0000000000")
    c.setFont("DejaVu-Bold", 20)
    c.drawRightString(w - 20 * mm, h - 25 * mm, "FATURA")

    c.setStrokeColor(colors.HexColor("#0f766e"))
    c.setLineWidth(1.2)
    c.line(20 * mm, h - 42 * mm, w - 20 * mm, h - 42 * mm)

    y = h - 52 * mm
    c.setFont("DejaVu-Bold", 10)
    c.drawString(20 * mm, y, "SAYIN")
    c.setFont("DejaVu", 10)
    c.drawString(20 * mm, y - 5 * mm, "Lavanta Kafe")
    c.drawString(20 * mm, y - 10 * mm, "Deneme Cad. No: 12, Bornova / İzmir")
    meta = [("Fatura No", "YKM2026000000318"), ("Fatura Tarihi", "15.12.2026"),
            ("Son Ödeme Tarihi", "30.12.2026"), ("Senaryo", "e-Arşiv (örnek)")]
    for i, (k, v) in enumerate(meta):
        c.setFont("DejaVu-Bold", 9)
        c.drawString(115 * mm, y - i * 5 * mm, k)
        c.setFont("DejaVu", 9)
        c.drawRightString(w - 20 * mm, y - i * 5 * mm, v)

    y = h - 82 * mm
    c.setFillColor(colors.HexColor("#ccfbf1"))
    c.rect(20 * mm, y - 2 * mm, w - 40 * mm, 8 * mm, fill=1, stroke=0)
    c.setFillColor(colors.black)
    c.setFont("DejaVu-Bold", 9)
    for x, t, right in [(22, "Mal / Hizmet", False), (128, "Miktar", True), (157, "Birim Fiyat", True), (188, "Tutar", True)]:
        (c.drawRightString if right else c.drawString)(x * mm, y, t)
    c.setFont("DejaVu", 9)
    for item in items:
        y -= 9 * mm
        c.drawString(22 * mm, y, item["description"])
        c.drawRightString(128 * mm, y, str(item["quantity"]))
        c.drawRightString(157 * mm, y, fmt(item["unitPrice"], ",", ".") + " TL")
        c.drawRightString(188 * mm, y, fmt(item["amount"], ",", ".") + " TL")
    c.line(20 * mm, y - 4 * mm, w - 20 * mm, y - 4 * mm)

    y -= 12 * mm
    for label, value, bold in [("Mal Hizmet Toplam Tutarı", subtotal, False), ("Hesaplanan KDV (%20)", tax, False),
                               ("Ödenecek Tutar", total, True)]:
        c.setFont("DejaVu-Bold" if bold else "DejaVu", 10)
        c.drawString(115 * mm, y, label)
        c.drawRightString(188 * mm, y, fmt(value, ",", ".") + " TL")
        y -= 7 * mm

    c.setFont("DejaVu", 8)
    c.setFillColor(colors.HexColor("#475569"))
    c.drawString(20 * mm, 30 * mm, "Ödeme: Havale/EFT. IBAN bilgisi ayrıca iletilir.")
    c.drawString(20 * mm, 25 * mm, "Portfolyo demosu için üretilmiş uydurma bir belgedir. Gerçek bir firmaya ait değildir.")
    c.save()
    return data


# --------------------------------------------------------------------------------------
# Receipt images
# --------------------------------------------------------------------------------------
def draw_receipt(lines: list[tuple[str, str]], path: Path, width_chars: int = 34, rotate: float = 0,
                 noise: bool = False) -> None:
    mono = ImageFont.truetype(str(FONT_DIR / "DejaVuSansMono.ttf"), 22)
    bold = ImageFont.truetype(str(FONT_DIR / "DejaVuSansMono-Bold.ttf"), 22)
    char_w = mono.getbbox("M")[2]
    line_h = 32
    pad = 36
    paper_w = width_chars * char_w + pad * 2
    paper_h = len(lines) * line_h + pad * 2
    paper = Image.new("RGB", (paper_w, paper_h), (252, 251, 247))
    d = ImageDraw.Draw(paper)
    for i, (style, text) in enumerate(lines):
        y = pad + i * line_h
        font = bold if style.startswith("b") else mono
        if style.endswith("c"):
            tw = font.getbbox(text)[2]
            d.text(((paper_w - tw) / 2, y), text, fill=(30, 30, 30), font=font)
        else:
            d.text((pad, y), text, fill=(30, 30, 30), font=font)

    bg = Image.new("RGB", (paper_w + 160, paper_h + 160), (120, 116, 110))
    if rotate:
        paper = paper.rotate(rotate, expand=True, fillcolor=(120, 116, 110), resample=Image.BICUBIC)
    bg.paste(paper, ((bg.width - paper.width) // 2, (bg.height - paper.height) // 2))
    if noise:
        bg = bg.filter(ImageFilter.GaussianBlur(0.8))
    bg.save(path, optimize=True)


def lr(left: str, right: str, width: int = 34) -> str:
    return left + " " * max(1, width - len(left) - len(right)) + right


def cafe_receipt() -> dict:
    items = [
        line("Flat white", "2", "3.80"),
        line("Almond croissant", "1", "3.20"),
        line("Sparkling water 0.5L", "1", "2.40"),
    ]
    total = money(sum(i["amount"] for i in items))  # prices include 10% VAT
    net = money(total / Decimal("1.10"))
    vat = total - net
    data = {
        "documentType": "receipt",
        "vendorName": "Copperleaf Coffee House",
        "vendorTaxId": "VAT EX000000000",
        "vendorAddress": "9 Sample Square, Old Town",
        "customerName": None,
        "documentNumber": "0042-1187",
        "issueDate": "2026-12-19",
        "dueDate": None,
        "currency": "EUR",
        "lineItems": items,
        "subtotal": net,
        "taxRate": Decimal("10"),
        "taxAmount": vat,
        "total": total,
        "paymentMethod": "Card",
    }
    rows = [
        ("bc", "COPPERLEAF COFFEE HOUSE"),
        ("c", "9 Sample Square, Old Town"),
        ("c", "VAT no. EX000000000"),
        ("", "-" * 34),
        ("", lr("Receipt 0042-1187", "19/12/2026")),
        ("", lr("Table 4", "10:42")),
        ("", "-" * 34),
    ]
    for it in items:
        label = f"{it['quantity']} x {it['description']}"
        rows.append(("", lr(label[:24], fmt(it["amount"]))))
    rows += [
        ("", "-" * 34),
        ("", lr("Net amount", fmt(net))),
        ("", lr("VAT 10%", fmt(vat))),
        ("b", lr("TOTAL EUR", fmt(total))),
        ("", lr("Paid by card", fmt(total))),
        ("", ""),
        ("c", "Thank you, see you soon!"),
        ("c", "(fictional sample receipt)"),
    ]
    draw_receipt(rows, OUT / "cafe-receipt.png")
    return data


def hardware_receipt() -> dict:
    """The printed total is 2.00 higher than the items add up to, so the review screen flags it."""
    items = [
        line("Wood screws 4x40 (100)", "1", "6.90"),
        line("Wall plugs 8mm (50)", "2", "3.45"),
        line("Paint roller 25cm", "1", "8.99"),
        line("Masking tape 38mm", "3", "2.79"),
        line("Sandpaper assorted", "1", "4.50"),
    ]
    subtotal = money(sum(i["amount"] for i in items))
    tax = money(subtotal * Decimal("0.07"))
    printed_total = subtotal + tax + Decimal("2.00")
    data = {
        "documentType": "receipt",
        "vendorName": "Northgate Hardware Depot",
        "vendorTaxId": None,
        "vendorAddress": "1200 Example Road, Lakeside",
        "customerName": None,
        "documentNumber": "T-58213",
        "issueDate": "2026-12-21",
        "dueDate": None,
        "currency": "USD",
        "lineItems": items,
        "subtotal": subtotal,
        "taxRate": Decimal("7"),
        "taxAmount": tax,
        "total": printed_total,
        "paymentMethod": "Cash",
    }
    rows = [
        ("bc", "NORTHGATE HARDWARE DEPOT"),
        ("c", "1200 Example Road, Lakeside"),
        ("", "-" * 34),
        ("", lr("TRANS T-58213", "12/21/26 16:05")),
        ("", "-" * 34),
    ]
    for it in items:
        rows.append(("", it["description"][:34]))
        rows.append(("", lr(f"  {it['quantity']} @ {fmt(it['unitPrice'])}", fmt(it["amount"]))))
    rows += [
        ("", "-" * 34),
        ("", lr("SUBTOTAL", fmt(subtotal))),
        ("", lr("TAX 7.00%", fmt(tax))),
        ("b", lr("TOTAL", fmt(printed_total))),
        ("", lr("CASH", "50.00")),
        ("", lr("CHANGE", fmt(Decimal("50.00") - printed_total))),
        ("", ""),
        ("c", "(fictional sample receipt)"),
    ]
    draw_receipt(rows, OUT / "hardware-receipt.png", rotate=-2.5, noise=True)
    return data


SAMPLES = [
    ("studio-invoice", "studio-invoice.pdf", "application/pdf", "Design studio invoice",
     "English PDF invoice in USD with sales tax.", studio_invoice, {}),
    ("yakamoz-fatura", "yakamoz-fatura.pdf", "application/pdf", "Turkish software invoice",
     "Turkish PDF invoice in TRY with 20% VAT (KDV).", turkish_invoice, {}),
    ("cafe-receipt", "cafe-receipt.png", "image/png", "Café receipt",
     "Photo of a short receipt in EUR, prices include VAT.", cafe_receipt, {}),
    ("hardware-receipt", "hardware-receipt.png", "image/png", "Hardware store receipt",
     "Slightly tilted, blurry photo whose printed total doesn't add up.", hardware_receipt,
     {"notes": ["The printed total is 2.00 higher than subtotal plus tax."], "lowConfidence": {"total": 0.62}}),
]

CONF_KEYS = ["vendorName", "documentNumber", "issueDate", "dueDate", "currency", "subtotal", "taxAmount", "total"]


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    index = []
    for sid, file_name, media, title, description, build, extra in SAMPLES:
        data = build()
        confidence = {k: 0.97 for k in CONF_KEYS}
        if data.get("dueDate") is None:
            confidence["dueDate"] = 0.9
        confidence.update(extra.get("lowConfidence", {}))
        data["confidence"] = confidence
        data["notes"] = extra.get("notes", [])
        (OUT / f"{sid}.json").write_text(json.dumps(data, default=to_json, ensure_ascii=False, indent=2) + "\n",
                                         encoding="utf-8")
        index.append({"id": sid, "fileName": file_name, "mediaType": media, "title": title,
                      "description": description})
        print(f"wrote {file_name} and {sid}.json")
    (OUT / "index.json").write_text(json.dumps(index, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
