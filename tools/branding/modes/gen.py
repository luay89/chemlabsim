"""Draws the illustrations of the home screen's modes as SVG (256 x 256, transparent).
Usage: python3 gen.py        writes <mode>.svg next to this file; render.js turns them into the PNGs the app loads."""
import pathlib
HERE = pathlib.Path(__file__).parent
GLASS = 'fill="#ffffff" fill-opacity=".38" stroke="#5b7a92" stroke-width="5" stroke-linejoin="round"'
DEFS = '''<defs>
<linearGradient id="yel" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffe36b"/><stop offset="1" stop-color="#f2b705"/></linearGradient>
<linearGradient id="grn" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#c9ffb0"/><stop offset=".45" stop-color="#4fd86a"/><stop offset="1" stop-color="#159a6a"/></linearGradient>
<linearGradient id="org" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffd25a"/><stop offset=".55" stop-color="#ff9130"/><stop offset="1" stop-color="#f0532d"/></linearGradient>
<linearGradient id="pnk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffc0dd"/><stop offset="1" stop-color="#ee5fa3"/></linearGradient>
<linearGradient id="blu" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8fd4ff"/><stop offset="1" stop-color="#3a9be8"/></linearGradient>
</defs>'''
SHADOW = '<ellipse cx="128" cy="232" rx="84" ry="11" fill="#1d3447" fill-opacity=".13"/>'

def beaker(x, y, w, h, fill, level):
    top = y + h * (1 - level)
    r = 16
    return (f'<path d="M{x+4} {top} H{x+w-4} V{y+h-r} Q{x+w-4} {y+h-4} {x+w-r-4} {y+h-4} H{x+r+4} Q{x+4} {y+h-4} {x+4} {y+h-r} Z" fill="{fill}"/>'
            f'<ellipse cx="{x+w/2}" cy="{top}" rx="{w/2-4}" ry="8" fill="#fff" fill-opacity=".35"/>'
            f'<path d="M{x-8} {y} H{x+w+8} M{x} {y} V{y+h-r} Q{x} {y+h} {x+r} {y+h} H{x+w-r} Q{x+w} {y+h} {x+w} {y+h-r} V{y}" {GLASS}/>'
            f'<path d="M{x+16} {y+16} V{y+h-26}" stroke="#fff" stroke-width="7" stroke-linecap="round" opacity=".75"/>')

def flame(cx, base, w, h, fill, core):
    def one(w, h, f, o=1):
        return (f'<path d="M{cx} {base-h} C{cx+w*.18} {base-h*.7} {cx+w*.55} {base-h*.55} {cx+w*.5} {base-h*.24} '
                f'C{cx+w*.46} {base-h*.05} {cx+w*.2} {base} {cx} {base} C{cx-w*.2} {base} {cx-w*.48} {base-h*.06} {cx-w*.5} {base-h*.26} '
                f'C{cx-w*.52} {base-h*.48} {cx-w*.12} {base-h*.6} {cx} {base-h} Z" fill="{f}" opacity="{o}"/>')
    return one(w * 1.35, h * 1.12, fill, .22) + one(w, h, fill) + one(w * .5, h * .5, core, .85)

ART = {
 'mix': SHADOW + '<g transform="rotate(38 176 58)"><rect x="150" y="14" width="52" height="84" rx="10" fill="url(#yel)" fill-opacity=".25"/>'
        f'<path d="M150 8 V88 Q150 98 160 98 H192 Q202 98 202 88 V8" {GLASS}/></g>'
        '<path d="M139 86 C132 104 130 120 130 168" stroke="#dff1fb" stroke-width="9" fill="none" stroke-linecap="round"/>'
        + beaker(60, 112, 136, 116, 'url(#yel)', .62) +
        '<g fill="#fff7c4"><circle cx="100" cy="184" r="6"/><circle cx="150" cy="198" r="5"/><circle cx="124" cy="206" r="7"/><circle cx="168" cy="178" r="4"/></g>',
 'burn': SHADOW + flame(128, 200, 92, 172, 'url(#grn)', '#f3ffd9') +
        '<path d="M52 194 Q128 232 204 194 L196 206 Q128 244 60 206 Z" fill="#cfe2ee" stroke="#5b7a92" stroke-width="5" stroke-linejoin="round"/>',
 # An iron sheet going rusty from one corner, in moving moist air.
 'air': SHADOW + '<g transform="rotate(-7 128 140)"><rect x="66" y="78" width="124" height="142" rx="8" fill="#b9c6cf" stroke="#5b7a92" stroke-width="5"/>'
        '<path d="M80 94 V160" stroke="#fff" stroke-width="8" stroke-linecap="round" opacity=".8"/>'
        '<path d="M187 112 C164 116 172 142 148 146 C126 150 134 176 108 180 C92 184 92 204 84 217 H182 Q187 217 187 212 Z" fill="#d9772f"/>'
        '<path d="M187 160 C172 166 172 188 152 194 C140 198 142 210 138 217 H182 Q187 217 187 212 Z" fill="#a84f1d"/>'
        '<g fill="#d9772f"><circle cx="146" cy="116" r="7"/><circle cx="112" cy="150" r="5"/><circle cx="92" cy="186" r="5"/></g></g>'
        '<g stroke="#5fb0e6" stroke-width="9" fill="none" stroke-linecap="round"><path d="M20 54 H122 q20 0 20 -18 q0 -16 -16 -16 q-12 0 -14 11"/><path d="M104 60 H206 q22 0 22 -20 q0 -17 -17 -17"/></g>',
 'titration': SHADOW + f'<rect x="112" y="6" width="30" height="104" rx="5" {GLASS}/><rect x="116" y="40" width="22" height="66" fill="url(#blu)" opacity=".7"/>'
        '<path d="M127 110 V132" stroke="#5b7a92" stroke-width="8"/><path d="M106 120 H148" stroke="#e8693a" stroke-width="10" stroke-linecap="round"/>'
        '<path d="M127 138 q9 14 0 20 q-9 -6 0 -20" fill="#ee5fa3"/>'
        '<path d="M96 168 H160 M106 168 V180 L70 220 Q66 230 78 230 H176 Q190 230 184 220 L150 180 V168" '+GLASS+'/>'
        '<path d="M91 200 H164 L181 221 Q184 227 176 227 H79 Q71 227 74 221 Z" fill="url(#pnk)"/>'
        '<g stroke="#5b7a92" stroke-width="3"><path d="M112 30 h10 M112 48 h10 M112 66 h10 M112 84 h10"/></g>',
 'heating': SHADOW + '<g stroke="#9db6c6" stroke-width="8" fill="none" stroke-linecap="round" opacity=".9"><path d="M100 58 q-14 -14 0 -26 t0 -24"/><path d="M130 52 q-14 -14 0 -26 t0 -22"/><path d="M160 58 q-14 -14 0 -26 t0 -24"/></g>'
        + beaker(74, 78, 108, 104, 'url(#blu)', .6) +
        '<g fill="#fff" opacity=".85"><circle cx="106" cy="152" r="6"/><circle cx="130" cy="164" r="8"/><circle cx="152" cy="146" r="5"/><circle cx="122" cy="136" r="4"/></g>'
        '<rect x="72" y="183" width="112" height="9" rx="4" fill="#ff6a3c"/><rect x="50" y="192" width="156" height="36" rx="10" fill="#52687a"/><circle cx="182" cy="210" r="9" fill="#dbe6ed"/><circle cx="76" cy="210" r="5" fill="#ff6a3c"/>',
 'flame': SHADOW + flame(118, 150, 66, 128, '#ff4f6d', '#ffe1c9') +
        '<path d="M242 96 L128 74" stroke="#7a8c99" stroke-width="6" stroke-linecap="round"/><circle cx="122" cy="73" r="9" fill="none" stroke="#7a8c99" stroke-width="6"/>'
        '<rect x="106" y="150" width="24" height="60" fill="#8fa3b0" stroke="#5b7a92" stroke-width="5"/><rect x="98" y="172" width="40" height="13" rx="5" fill="#c9843a"/><path d="M70 228 Q74 208 118 208 Q162 208 166 228 Z" fill="#52687a"/>',
 'table': ''.join(f'<rect x="{18+c*32}" y="{52+r*32}" width="27" height="27" rx="6" fill="{f}"/>' for r, row in enumerate([
          'r......', 'rr..ggb', 'rryyggb', 'ryyyygb', 'ryyyygb']) for c, k in enumerate(row) if k != '.' for f in [{'r':'#ef6a5a','y':'#f3b63f','g':'#3fae7c','b':'#5a8ff0'}[k]]),
 'learn': SHADOW + '<rect x="58" y="22" width="140" height="202" rx="16" fill="#fff" stroke="#5b7a92" stroke-width="5"/><rect x="98" y="10" width="60" height="26" rx="9" fill="#52687a"/>'
        + ''.join(f'<circle cx="86" cy="{y}" r="13" fill="{c}"/><rect x="110" y="{y-6}" width="{w}" height="12" rx="6" fill="#c8d6e0"/>' for y, c, w in [(74, '#3fae7c', 66), (118, '#3fae7c', 54), (162, '#f3b63f', 66)])
        + '<g stroke="#fff" stroke-width="5" fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="M80 74 l5 5 l8 -10"/><path d="M80 118 l5 5 l8 -10"/></g><rect x="110" y="194" width="42" height="10" rx="5" fill="#e3ebf0"/>',
 # The home button in the lab: white on the dark button.
 'home': '<path d="M28 126 L128 36 L228 126" fill="none" stroke="#fff" stroke-width="22" stroke-linecap="round" stroke-linejoin="round"/>'
         '<path d="M60 130 V208 Q60 220 72 220 H104 V164 Q104 156 112 156 H144 Q152 156 152 164 V220 H184 Q196 220 196 208 V130 L128 70 Z" fill="#fff"/>',
}
for name, art in ART.items():
    (HERE / f'{name}.svg').write_text(f'<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">{DEFS}{art}</svg>\n')
