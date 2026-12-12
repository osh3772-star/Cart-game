"""Bake the front-only set pieces and sign lettering. Pillow, Windows Meiryo Bold.
Run from project root. Coordinates in the 2048 atlas are shared with StoryPanels.cs.
No source photographs or font files are bundled in the player.
"""
from math import pi, sin, cos, tau
from PIL import Image, ImageDraw, ImageFont

atlas = Image.new("RGBA", (2048, 2048))
d = ImageDraw.Draw(atlas)
ink = "#392634"


def oval(x, y, w, h, color, border=0):
    d.ellipse((x-w, y-h, x+w, y+h), color, ink, border)


def line(points, color=ink, width=9):
    d.line(points, color, width, joint="curve")


def words(x, y, text, size, color=ink):
    font = ImageFont.truetype("C:/Windows/Fonts/meiryob.ttc", size)
    d.text((x, y), text, color, font, anchor="mm")


# C020. Four frontal silhouettes, ordered as in the woodland performance.
for i, hue in enumerate(("#d7c5f7", "#d3ef8a", "#ff8b9f", "#fffefb")):
    x = 256+512*i
    for border, paint in [(14, ink), (0, hue)]:
        def pad(a, b, u, v):
            oval(x+a, b, u+border, v+border, paint)

        for side in (-1, 1):
            pad(side*43, 556, 34, 46)
            pad(side*168, 394, 38, 38)
            if i != 3:
                pad(side*124, 90, 37, 39)
        if i == 1:
            d.polygon([(x-69-border, 88), (x-42, 24-border), (x+3, 82),
                       (x+56, 25-border), (x+67+border, 97)], paint)
        if i == 3:
            d.polygon([(x+15, 86), (x+71, 19-border), (x+96+border, 95)], paint)
        pad(0, 389, 164, 153)
        pad(0, 245, 203, 186)
    oval(x, 250, 169, 132, "#617377", 13)
    for side in (-1, 1):
        for j in (-1, 0, 1):
            u = x+side*108+j*17
            line((u+4, 244, u-4, 266), width=7)
    for v in (426, 480):
        oval(x, v, 16, 16, "white", 10)

# C046. Crop below the shoulders. The rail in the scene covers the lower edge.
lemon = "#fff497"
oval(395, 983, 362, 190, lemon, 17)
oval(397, 858, 226, 203, lemon, 16)
oval(397, 949, 185, 143, lemon)
oval(392, 827, 73, 71, "#fffbf9", 15)
d.arc((364, 815, 420, 860), 205, 335, ink, 7)
for width, color in [(78, ink), (54, '#ffc387')]:
    lip = [(271+i, 927-int(0.00145*(i-104)**2)) for i in range(259)]
    line(lip, color, width+30)

    for a, b in (lip[0], lip[-1]):
        oval(a, b, width/2+15, width/2+15, color)
line([(270+i, 928-int(.00145*(i-104)**2)) for i in range(259)], ink, 8)
d.arc((354, 962, 419, 982), 23, 160, ink, 7)

# C045. Badge, bounded by the circular crop in the single front reference.
x, y = 1080, 907
oval(x, y, 248, 248, "#732f72", 14)
for j in range(18):
    a = tau*j/18
    u, v = x+217*cos(a), y+217*sin(a)
    d.polygon([(u+r*cos(k*pi/5), v+r*sin(k*pi/5)) for k in range(10)
               for r in [15 if k%2 == 0 else 7]], "#ffd584")
blue = "#8dc9e2"
d.rounded_rectangle((935, 926, 1221, 1094), 55, "#fffef8", ink, 10)
d.rectangle((966, 1080, 1197, 1101), blue, ink, 7)
d.rectangle((1062, 1075, 1102, 1106), "white", ink, 7)
for s in (-1, 1):
    oval(x+44*s, 936, 51, 29, blue, 8)
d.rounded_rectangle((963, 757, 1195, 933), 52, "#fffefa", ink, 9)
oval(x, 767, 97, 32, "white", 8)
line((1134, 766, 1177, 702), ink, 22)
line((1134, 766, 1177, 702), "white", 9)
for u in (1050, 1100):
    oval(u, 850, 7, 7, ink)
line((1048, 1024, 1063, 990, 1082, 1012, 1097, 990, 1111, 1024))
d.rounded_rectangle((1183, 915, 1290, 1010), 28, blue, ink, 10)
for j in range(3):
    line((1210+j*22, 957, 1207+j*22, 1000), width=6)

# S002, S010, S014. Only wording visible on the signs.
words(1468, 784, "古", 166)
words(1468, 1002, "本", 166)
words(500, 1298, "お宝こちら", 155)
words(500, 1508, "あけるのは", 142)
words(500, 1672, "ゆうしょう", 142)
words(1510, 1300, "たこ焼き", 168, "#fff6da")
words(1510, 1530, "かき氷", 176, "#d23142")
words(1812, 916, "氷", 230, "#d23142")
atlas.save("Assets/Tour/StoryPanels.png")



# The three old course symbols depicted the gondola, picnic basket and barn.
# Bake the new silhouettes in the same white keyline at a 36 px display size.
cream = "#fff7dc"
for number, bg in [(4, "#0364d9"), (6, "#f75269"), (9, "#7e041c")]:
    symbol = Image.new("RGB", (1024, 1024), bg)
    d = ImageDraw.Draw(symbol)

    def fill(points, hue):
        d.polygon(points, hue)
        d.line(points+[points[0]], cream, 20, joint="curve")

    d.ellipse((127, 112, 897, 881), "#ffb22e", cream, 20)
    if number == 4:
        d.rectangle((224, 397, 800, 760), "#ffb488", cream, 20)
        d.rectangle((387, 459, 599, 752), "#674458", cream, 18)
        fill([(56, 409), (310, 171), (709, 171), (964, 409)], "#c5402c")
        for u in range(5):
            line((366+72*u, 176, 244+134*u, 404), cream, 13)
        line((677, 394, 677, 588), "#78402a", 13)
        d.ellipse((617, 458, 736, 594), "#ee3b39", cream, 12)
        for j in range(2):
            line([(x, 763+j*84+int(30*sin(x/71))) for x in range(95, 933)], cream, 72)
            line([(x, 763+j*84+int(30*sin(x/71))) for x in range(95, 933)], "#24bace", 41)
    elif number == 6:
        line((493, 124, 609, 771), "#774530", 42)
        fill([(57, 436), (494, 105), (968, 314)], "#fff2c4")
        fill([(293, 399), (494, 105), (714, 348)], "#ff9367")
        for j in range(6):
            x = 181+112*j
            y = [523, 472, 498][j % 3]
            d.rectangle((x, y, x+109, 734), ["#3e8e80", "#6d4878", "#c34231"][j % 3], cream, 14)
            line((x+27, y+58, x+83, y+58), cream, 17)
        fill([(113, 683), (911, 683), (860, 866), (174, 866)], "#a96234")
    else:
        fill([(370, 766), (453, 633), (445, 489), (240, 328), (492, 400),
              (788, 281), (587, 497), (588, 640), (658, 751)], "#733922")
        for border in (22, 0):
            for x, y, r in [(281, 389, 169), (430, 275, 173), (656, 303, 192), (781, 422, 119), (519, 355, 163)]:
                r += border
                d.ellipse((x-r, y-r, x+r, y+r), cream if border else "#21734a")
        for x, y, r in [(275, 349, 105), (426, 232, 107), (616, 236, 119)]:
            d.ellipse((x-r, y-r, x+r, y+r), "#65a642")
        fill([(72, 777), (267, 706), (506, 719), (756, 783), (854, 857),
              (508, 913), (240, 865)], "#80b94b")
        fill([(226, 855), (639, 701), (934, 705), (771, 871), (518, 917)], "#24825c")
    symbol.save(f"Assets/Tour/Resources/Symbols/course{number:02}.png")
