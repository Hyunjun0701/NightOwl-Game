"""NightOwl A0 포스터 (841 x 1189 mm, 세로) 만들기.

실행: python docs/panel_a0/build_panel.py [촬영 폴더]
  촬영 폴더 기본값 TestResults/visual/r38_poster/shots. 키 아트는 A0 비율의 세로 창에서 찍는다:
    powershell -NoProfile -ExecutionPolicy Bypass -Command "& './Tools/visual_pass.ps1' -Tag r38_poster -NoBuild -Seconds 60
      -Width 764 -Height 1080 -Flags '-view','3','-pixel','4','-autotest-panelonly','-look','pixh=1080'"
  (픽셀 격자도 764 x 1080: 화면 한 점이 게임 픽셀 하나)
1. 실제 게임 장면(panel_hero)을 6배로 늘려(가장 가까운 픽셀) out/assets/hero.jpg 로 둔다. 픽셀이 번지지 않는다.
2. Edge(헤드리스)로 panel.html 을 A0 PDF 로 인쇄하고, 미리보기 PNG 를 만든다.
3. PDF 쪽 크기(841 x 1189 mm)와 글꼴이 들어갔는지 확인한다.
"""
import os, subprocess, sys
from PIL import Image
import pymupdf as fitz

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(HERE, 'out')
ASSETS = os.path.join(OUT, 'assets')
SHOTS = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'TestResults', 'visual', 'r38_poster', 'shots')
EDGE = r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
PDF = os.path.join(OUT, 'NightOwl_A0_panel.pdf')
PNG = os.path.join(OUT, 'NightOwl_A0_preview.png')


def assets():
    fs = [f for f in sorted(os.listdir(SHOTS)) if f.endswith('_panel_hero.png')]
    if not fs:
        raise FileNotFoundError(f'panel_hero 없음: {SHOTS}')
    hero = Image.open(os.path.join(SHOTS, fs[-1])).convert('RGB')
    assert hero.height > hero.width, '키 아트가 세로가 아니다: -Width 764 -Height 1080 창에서 찍을 것'
    os.makedirs(ASSETS, exist_ok=True)
    # 764 px 를 6배 -> 4584 px (841 mm 에 약 138 dpi, 게임 픽셀 하나가 1.1 mm)
    hero = hero.resize((hero.width * 6, hero.height * 6), Image.NEAREST)
    hero.save(os.path.join(ASSETS, 'hero.jpg'), quality=94, subsampling=0)


def render():
    html = os.path.join(HERE, 'panel.html')
    subprocess.run([EDGE, '--headless=new', '--disable-gpu', '--no-pdf-header-footer', '--run-all-compositor-stages-before-draw',
                    '--virtual-time-budget=15000', '--allow-file-access-from-files', f'--print-to-pdf={PDF}',
                    'file:///' + html.replace('\\', '/')], check=True, timeout=300)
    doc = fitz.open(PDF)
    page = doc[0]
    w, h = page.rect.width / 72 * 25.4, page.rect.height / 72 * 25.4
    fonts = sorted({f[3] for f in page.get_fonts()})
    print(f'PDF {PDF}\n  쪽 {len(doc)}  크기 {w:.1f} x {h:.1f} mm  글꼴 {fonts}')
    assert len(doc) == 1 and abs(w - 841) < 1 and abs(h - 1189) < 1, '포스터가 A0 한 쪽이 아니다'
    # 미리보기: 쪽 전체를 폭 2400 px 로
    page.get_pixmap(matrix=fitz.Matrix(2400 / page.rect.width, 2400 / page.rect.width)).save(PNG)
    print(f'미리보기 {PNG}  PDF {os.path.getsize(PDF) / 1e6:.1f} MB')


if __name__ == '__main__':
    assets()
    render()
