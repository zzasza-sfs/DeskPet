from PIL import Image, ImageDraw
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EXTRA = os.path.join(ROOT, "Assets", "room", "extra")
os.makedirs(EXTRA, exist_ok=True)

def save_px(img, path):
    img.save(path, "PNG")
    print("Wrote", os.path.relpath(path, ROOT), img.size)

# 1. DIY Custom Pixel Painting Frame (44x36)
def make_diy_frame():
    img = Image.new("RGBA", (44, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Outer wood frame
    d.rectangle([0, 0, 43, 35], fill=(120, 74, 38, 255), outline=(66, 40, 22, 255))
    d.rectangle([2, 2, 41, 33], fill=(182, 126, 70, 255), outline=(96, 58, 30, 255))
    # Default cute pixel landscape canvas inside (4..39, 4..31)
    d.rectangle([4, 4, 39, 18], fill=(128, 198, 246, 255))
    d.rectangle([4, 19, 39, 31], fill=(126, 196, 118, 255))
    # Sun + little hill + cloud
    d.ellipse([28, 6, 35, 13], fill=(255, 232, 118, 255))
    d.rectangle([8, 8, 17, 12], fill=(255, 255, 255, 255))
    d.rectangle([10, 6, 15, 8], fill=(255, 255, 255, 255))
    d.polygon([(4, 24), (16, 14), (28, 24)], fill=(96, 162, 108, 255))
    d.polygon([(18, 25), (30, 16), (39, 25)], fill=(82, 142, 98, 255))
    save_px(img, os.path.join(EXTRA, "furn_diy_frame.png"))

# 2. Golden Achievement Trophy Shelf (44x56)
def make_trophy_shelf():
    img = Image.new("RGBA", (44, 56), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Cabinet body
    d.rectangle([2, 4, 41, 53], fill=(154, 102, 58, 255), outline=(68, 42, 24, 255))
    d.rectangle([5, 7, 38, 24], fill=(92, 62, 38, 255))
    d.rectangle([5, 28, 38, 45], fill=(92, 62, 38, 255))
    # Legs
    d.rectangle([4, 52, 9, 55], fill=(96, 58, 30, 255))
    d.rectangle([34, 52, 39, 55], fill=(96, 58, 30, 255))
    # Gold Trophy on top shelf
    d.rectangle([16, 11, 27, 19], fill=(250, 206, 72, 255), outline=(146, 102, 20, 255))
    d.rectangle([20, 19, 23, 22], fill=(218, 166, 44, 255))
    d.rectangle([17, 22, 26, 24], fill=(120, 74, 34, 255))
    # Badges / medals on second shelf
    d.ellipse([9, 32, 17, 40], fill=(110, 220, 250, 255), outline=(44, 112, 148, 255))
    d.ellipse([20, 31, 28, 39], fill=(255, 132, 162, 255), outline=(148, 48, 76, 255))
    d.rectangle([31, 32, 36, 42], fill=(255, 222, 102, 255), outline=(148, 108, 28, 255))
    save_px(img, os.path.join(EXTRA, "furn_trophy_shelf.png"))

# 3. New Year Festive Lantern (32x48)
def make_newyear_lantern():
    img = Image.new("RGBA", (32, 48), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Cord
    d.rectangle([15, 0, 16, 8], fill=(240, 198, 72, 255))
    # Top gold cap
    d.rectangle([10, 8, 21, 12], fill=(246, 196, 62, 255), outline=(112, 62, 20, 255))
    # Red glowing lantern body
    d.ellipse([4, 11, 27, 34], fill=(224, 48, 46, 255), outline=(118, 22, 22, 255))
    d.ellipse([9, 13, 22, 32], fill=(244, 78, 56, 255))
    # Gold center emblem
    d.rectangle([13, 19, 18, 25], fill=(255, 222, 92, 255))
    # Bottom gold cap & tassel
    d.rectangle([10, 33, 21, 36], fill=(246, 196, 62, 255), outline=(112, 62, 20, 255))
    d.rectangle([14, 37, 17, 46], fill=(224, 48, 46, 255))
    d.rectangle([13, 43, 18, 46], fill=(255, 214, 78, 255))
    save_px(img, os.path.join(EXTRA, "furn_newyear_lantern.png"))

if __name__ == "__main__":
    make_diy_frame()
    make_trophy_shelf()
    make_newyear_lantern()
