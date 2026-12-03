"""Phone-friendly page of mockups to pick from, served by GitHub Pages next to the web build.

    python tools/mockup_page.py <spec.json>

spec.json: {"slug": "2026-12-03-props", "title": "...", "lead": "...",
            "sections": [{"title": "...", "note": "...", "items": [{"img": "path.png", "name": "...", "desc": "...", "pick": false}]}]}

Writes site/mockups/<slug>/ (index.html + 1600 px JPGs) and the list page site/mockups/index.html.
tools/deploy_web.sh publishes site/ at https://kwymm.github.io/dear-ocean/mockups/. The site is public:
never put the user's own reference images in it.
"""
import html
import json
import pathlib
import re
import sys

from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent.parent
SITE = ROOT / "site" / "mockups"

STYLE = """
:root{color-scheme:light dark;--bg:light-dark(#efe9f7,#1d1828);--card:light-dark(#fff,#2a2338);--ink:light-dark(#2a2140,#efe9f7);--soft:light-dark(#6b6082,#b9afcc);--brass:light-dark(#a8741f,#e0b25c);--line:light-dark(#ddd3ec,#3b3250)}
*{box-sizing:border-box;min-width:0}
body{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 "Gowun Dodum",system-ui,sans-serif;overflow-x:clip}
.wrap{max-width:860px;margin:0 auto;padding:24px 14px 48px}
h1,h2{font-family:Jua,"Gowun Dodum",sans-serif;font-weight:400;line-height:1.1;margin:0}
h1{font-size:clamp(28px,7vw,42px)}h2{font-size:25px;margin:38px 0 6px}
.lead,.note{color:var(--soft);margin:8px 0 16px}
a{color:var(--brass)}
.card{background:var(--card);border:1px solid var(--line);border-radius:18px;overflow:hidden;margin-bottom:16px}
.card button{display:block;width:100%;padding:0;border:0;background:#fbf6ee;cursor:zoom-in}
.card img{display:block;width:100%;height:auto}
.txt{padding:12px 16px 16px;display:grid;grid-template-columns:auto 1fr;gap:4px 12px;align-items:start}
.num{grid-row:span 2;font:26px/1 Jua,sans-serif;color:var(--card);background:var(--ink);border-radius:12px;width:44px;height:44px;display:grid;place-items:center}
.name{font:20px/1.2 Jua,sans-serif;display:flex;flex-wrap:wrap;gap:8px;align-items:center}
.pick{font:14px/1 "Gowun Dodum",sans-serif;color:var(--brass);border:1.5px solid var(--brass);border-radius:99px;padding:4px 9px}
.desc{color:var(--soft)}
.tip{font-size:14px;color:var(--soft)}
#big{position:fixed;inset:0;background:rgba(20,16,30,.94);display:none;flex-direction:column;z-index:9}
#big.on{display:flex}
#big .pan{flex:1;overflow:auto;display:flex;align-items:center}
#big img{width:220%;max-width:none;height:auto;display:block}
@media(min-width:900px){#big img{width:100%}}
#big .bar{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:10px 14px;color:#fff}
#big .bar button{font:18px Jua,sans-serif;min-height:44px;padding:0 18px;border-radius:12px;border:0;background:#fff;color:#2a2140}
button:focus-visible{outline:3px solid var(--brass);outline-offset:2px}
li{margin:10px 0;font-size:18px}
"""

SCRIPT = """{
const big=document.getElementById("big"),img=document.getElementById("bigImg"),title=document.getElementById("bigTitle"),close=document.getElementById("close");
let opener=null;
document.addEventListener("click",e=>{const b=e.target.closest("button[data-src]");if(!b)return;opener=b;img.src=b.dataset.src;img.alt=b.dataset.title;title.textContent=b.dataset.title;big.classList.add("on");close.focus();});
const hide=()=>{big.classList.remove("on");if(opener)opener.focus();};
close.addEventListener("click",hide);
document.addEventListener("keydown",e=>{if(e.key==="Escape"&&big.classList.contains("on"))hide();});
}"""


def page(title, body, viewer=True):
    e = html.escape
    view = ('<div id="big" role="dialog" aria-modal="true" aria-label="크게 보기"><div class="bar"><span id="bigTitle"></span>'
            '<button type="button" id="close">닫기</button></div><div class="pan"><img id="bigImg" alt=""></div></div>'
            f"<script>{SCRIPT}</script>") if viewer else ""
    return ("<!DOCTYPE html>\n<html lang=\"ko\"><head><meta charset=\"utf-8\">"
            "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">"
            f"<title>{e(title)}</title>"
            "<link href=\"https://fonts.googleapis.com/css2?family=Jua&family=Gowun+Dodum&display=swap\" rel=\"stylesheet\">"
            f"<style>{STYLE}</style></head><body><div class=\"wrap\">{body}</div>{view}</body></html>\n")


def build(spec):
    e = html.escape
    slug = spec["slug"]
    assert re.fullmatch(r"[a-z0-9-]+", slug), slug
    out = SITE / slug
    out.mkdir(parents=True, exist_ok=True)
    body = [f"<p><a href=\"../\">← 시안 목록</a></p><h1>{e(spec['title'])}</h1>"]
    if spec.get("lead"):
        body.append(f"<p class=\"lead\">{e(spec['lead'])}</p>")
    body.append("<p class=\"tip\">그림을 누르면 크게 보고 옆으로 밀어 볼 수 있어요</p>")
    n = 0
    for section in spec["sections"]:
        body.append(f"<h2>{e(section['title'])}</h2>")
        if section.get("note"):
            body.append(f"<p class=\"note\">{e(section['note'])}</p>")
        for i, item in enumerate(section["items"], 1):
            n += 1
            name = f"{n:02d}.jpg"
            im = Image.open(ROOT / item["img"]).convert("RGB")
            if im.width > 1600:
                im = im.resize((1600, round(im.height * 1600 / im.width)), Image.LANCZOS)
            im.save(out / name, quality=82, optimize=True)
            label = f"{section['title']} {i}. {item['name']}"
            pick = '<span class="pick">추천</span>' if item.get("pick") else ""
            body.append(
                f"<div class=\"card\"><button type=\"button\" data-src=\"{name}\" data-title=\"{e(label)}\">"
                f"<img src=\"{name}\" alt=\"{e(label)}\" width=\"{im.width}\" height=\"{im.height}\" loading=\"lazy\"></button>"
                f"<div class=\"txt\"><span class=\"num\">{i}</span><span class=\"name\">{e(item['name'])}{pick}</span>"
                f"<span class=\"desc\">{e(item.get('desc', ''))}</span></div></div>")
    (out / "index.html").write_text(page(spec["title"], "".join(body)), encoding="utf-8")
    (out / "page.json").write_text(json.dumps({"title": spec["title"]}, ensure_ascii=False), encoding="utf-8")

    # The list page: newest first
    pages = sorted((p for p in SITE.iterdir() if (p / "page.json").exists()), key=lambda p: (p / "page.json").stat().st_mtime, reverse=True)
    items = "".join(f"<li><a href=\"{p.name}/\">{e(json.loads((p / 'page.json').read_text(encoding='utf-8'))['title'])}</a></li>"
                    for p in pages)
    (SITE / "index.html").write_text(page("Dear Ocean 시안", f"<h1>Dear Ocean 시안</h1><ul>{items}</ul>", viewer=False),
                                     encoding="utf-8")
    print(f"{out / 'index.html'} ({n} images)")


if __name__ == "__main__":
    build(json.loads(pathlib.Path(sys.argv[1]).read_text(encoding="utf-8")))
