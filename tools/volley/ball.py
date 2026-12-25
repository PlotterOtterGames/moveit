"""The ball's leather (2026-12-25), as code: six faces of three strips each, as a volleyball is sewn: volley_ball.png (3 x 2 tiles; VolleyBall.cs puts a tile on each side
of a round cube). Alpha is 1: the picture is the ball's whole colour.
    python tools/volley/ball.py"""
import os

import numpy as np
from PIL import Image

ART = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "MoveItGames", "Assets", "Games", "Volley", "Art"))
N, S = 128, 3      # a tile's size, drawn that much finer
WHITE, YELLOW, BLUE = (255, 252, 243), (255, 200, 46), (52, 124, 224)
# each face's three strips
FACES = [(WHITE, YELLOW, WHITE), (BLUE, WHITE, BLUE), (YELLOW, WHITE, YELLOW), (WHITE, BLUE, WHITE), (WHITE, YELLOW, BLUE), (BLUE, WHITE, YELLOW)]
n = N * S
y, x = (np.mgrid[0:n, 0:n] + 0.5) / n
sheet = np.zeros((2 * N, 3 * N, 4), np.uint8)
for i, strips in enumerate(FACES):
    a = np.zeros((n, n, 3))
    k = np.clip((x * 3).astype(int), 0, 2)
    for j, c in enumerate(strips):
        a[k == j] = c
    # the seams: a groove, its lips a little lighter; round the face's own edge too
    seam = np.minimum.reduce([np.abs(x * 3 - 1), np.abs(x * 3 - 2)]) / 3
    edge = np.minimum.reduce([x, y, 1 - x, 1 - y])
    d = np.minimum(seam, edge)
    groove = np.clip(1 - d / 0.017, 0, 1)
    lip = np.clip(1 - np.abs(d - 0.032) / 0.016, 0, 1) * 0.10
    soft = 0.93 + 0.07 * np.clip(d / 0.12, 0, 1)
    a = a * soft[..., None] * (1 - 0.52 * groove[..., None]) + 255 * lip[..., None] * (1 - groove[..., None]) * 0.5
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((N, N), Image.LANCZOS)
    r, c = divmod(i, 3)
    sheet[r * N:(r + 1) * N, c * N:(c + 1) * N, :3] = np.asarray(im)
sheet[..., 3] = 255
Image.fromarray(sheet).save(os.path.join(ART, "volley_ball.png"))
print("volley_ball.png", sheet.shape)
