"""Derive reusable, editable parts from the merged offline catalog."""
from collections import Counter, defaultdict
import re
from catalog import identity

# Keep accents attached to their base. Only accept an intact matching outline
# and known eye pairs. Never split dialogue, side profiles or multiline art.
FRAMES = ['()', '（）', 'ʕʔ', '꒰꒱', '[]', '【】', '༼༽', 'UU', '〔〕']
EYES = set('•◕＾T˘♡￣°¬◡╥✧ಠ◉ಥᵔ✖눈⌒⊙Φ^・･ﾟ˙☆★◠×≖꒪☉❛◔ᐢ⊚●ʘ≡✪ᵕ◦ᵒσ⊛❁✦☼◌；✩ᵘㅍ✷Ｔ;oO-=Q♥')
ASYM = {'≧':'≦', '>':'<', '｀':'´', '´':'`｀', 'ˊ':'ˋ', '◞':'◟', '˃':'˂',
        '◜':'◝', '╯':'╰', 'ᗒ':'ᗕ', 'ò':'ó', 'ó':'ò', '◣':'◢'}
MOUTHS = set('▽ωᴗ‿∀ヮ﹏_дεoᴥ︿人へ‸ᗜڡ益ロ3зДㅅ﹃×·꒳∇ᵕー-³︶༥◡口□▿Δ◇ᆺﻌᵒO艸皿ᗣꇴ꒫⌓∩︵﹀▵⌣ᗨ﹋﹍ᗢᗝᴖᴈᵋɞʖ⊖ᐜш◯︹෴ェｪ◊0θɷᗤρ') | {'‿‿','･ω･','・ω・','-ω-','･ｪ･'}
PAIRS = {(e,e) for e in EYES} | {(l,r) for l,rights in ASYM.items() for r in rights}
PAIRS.update([('•̀','•́'),('•́','•̀'),('˃̵','˂̵'),('•̥','•̥'),('˘͈','˘͈'),('･ิ','･ิ')])
BLUSH = ['｡','*','〃','˶','◍','=','๑','灬','✿','⁎','o','ღ','❁','ෆ','♡','⁄⁄','∗','꒦ິ','✽','＊','❀']
CHEEKS = [('', '')]+[(c,c) for c in BLUSH]+[('*',''),('','*'),('','✿'),('｡',''),('','｡'),('#',''),('´','`'),('´','｀')]
BORDER = re.escape(''.join(FRAMES).replace('U',''))
OUTER = rf'([^{BORDER}]{{0,10}})'
SHELL = re.compile(OUTER + rf'([{BORDER}U])([^{BORDER}]{{3,12}})([{BORDER}U])' + OUTER)
def split(s):
    if '\n' in s:return
    match=SHELL.fullmatch(s)
    if not match:return
    a,left,inner,right,b=match.groups()
    if left+right not in FRAMES:return
    for x,y in CHEEKS:
        if not inner.startswith(x) or not inner.endswith(y):continue
        body=inner[len(x):len(inner)-len(y)]
        for n in (1,2):
            for m in (1,2):
                l,mouth,r=body[:n],body[n:-m],body[-m:]
                if mouth in MOUTHS and (l,r) in PAIRS:
                    return a,left,x,l,mouth,r,y,right,b

# A style combines category evidence and compatible mouths. In particular
# keep crying faces off cheerful gestures and retain animal-specific noses.
STYLES = {
    '软萌': ('cute hug ryosangata', 'ωᴗᵕ꒳‿◡▽ᗜ'),
    '开心': ('ureshii excited egao', '▽∇∀ᗜヮ◡ωᴗ꒳'),
    '喜欢': ('suki hug', 'ω³εᴗ‿◡꒳ᵕ'),
    '害羞': ('tereru', 'ωᴗ꒳ڡ∀ᵕ'),
    '加油': ('ouen', 'ωᴗo∀_▽ᗜ'),
    '哭哭': ('cry tears', '﹏Ддω︿_‸︵'),
    '生气': ('okoru', '益皿Дへдзε□'),
    '惊讶': ('bikkuri panic', 'ДдO口□oロ◇'),
    '困惑': ('confused annoyed', '_ーωoд-'),
    '困了': ('nemui', 'ωᴗ-꒳ᵕO'),
    '猫': ('cat', 'ωェｪᆺ ･ω･ ・ω・ ･ｪ･'),
    '熊': ('bear dog', 'ᴥﻌɷ'),
    '狗': ('dog bear', 'ᴥﻌɷ'),
    '闪亮': ('magic kirakira', 'ω∀ᴗᗜ▽ヮ∇'),
    '吃喝': ('mogumogu', 'ڡ༥﹃ωᴗ'),
    '音乐': ('music', '³θε3o0∀ω'),
    '跳舞': ('dance excited', '∀ω꒳▽ᗜ∇o'),
    '学习': ('study', 'ωᴗ‿꒳∀▽'),
    '奔跑': ('run', 'ω∀▽Дᗜ꒳∇'),
    '招呼': ('greeting', 'ω∀▽ᴗ꒳ᵕ'),
}
SEEDS = {
    '软萌':'抱抱 小兔挥手 捧脸', '开心':'欢呼 撒花 开心转圈', '喜欢':'送心 递花 吹泡泡',
    '跳舞':'摇摆 跳舞', '生气':'掀桌 生气跺脚', '哭哭':'委屈落泪 哭哭求抱',
    '闪亮':'星星眼 魔法棒 星光魔法', '狗':'小狗贴贴', '猫':'猫猫打招呼 猫猫撒娇',
    '熊':'小熊抱抱', '加油':'举起双拳', '招呼':'打招呼', '学习':'写作业', '吃喝':'干杯',
}
# Only use observed pairs. Text, unmatched hands and dangling punctuation
# are excluded from freely interchangeable accessories.
HANDS = set('ヽﾉ ヽノ ヾﾉ ヾノ ＼／ ⊂⊃ ٩۶ ٩و ⸜⸝ ᕦᕤ ᕙᕗ ฅฅ ┐┌ ╮╭ ╰╯ ୧୨ ᕕᕗ ┗┛ ┏┓ ᜊᜊ ∩∩ ✌✌ ଘଓ ᐠᐟ ʅʃ ૮ა └┘ ◟◞ ԅԅ bb db oo'.split())
DECOR = set('♡♥✧✩☆♪♫✿❀☀✦✨🎀🌸💫💗⭐🎉💦💧💨☕🍵🍰🍜🐾❤💤🍙')
def unique(values):
    return list(dict.fromkeys(values))

def derive(rows,read):
    frames,eyes,mouths,hands,deco,triples=[Counter() for _ in range(6)]
    styles=defaultdict(Counter)
    cheeks=defaultdict(Counter)
    rules={k:(set(tags.split()),set(m.split()[0]) | set(m.split()[1:]))
           for k,(tags,m) in STYLES.items()}
    parsed=Counter()
    for text,_,cats,_,_,base in rows:
        p=split(identity(text))
        if not p:continue
        a,left,x,l,m,r,y,right,b=p
        parsed[base]+=1
        expr=' '.join((l,m,r))
        triples[expr]+=1
        eyes[l+' '+r]+=1
        mouths[m]+=1
        if x==y and x not in ('o','='):
            frames[left+x+' '+y+right]+=1
        if (len(a)==len(b)==1 and a+b in HANDS) or (not a and b in ('ゞ','ﾉ','ノ','っ','و','੭','ฅ','ﾉﾉﾞ')):
            hands[a+' '+b]+=1
        if ((not a or a==b) and b in DECOR) or (not b and a in DECOR):
            deco[a+' '+b]+=1
        for style,(tags,allowed) in rules.items():
            if tags.isdisjoint(cats):continue
            if m not in allowed:continue
            if style=='猫' and l=='=':continue
            if style=='哭哭' and l=='´' and m=='ω':continue
            if style=='生气' and m in 'εз' and l not in '｀•̀･ﾟ':continue
            if style=='哭哭' and l not in ('T','Ｔ',';','；','•́','•̥','╥','>','ಥ','◞','´'):continue
            if style=='困了' and l not in ('-','˘','ᵕ','´','=','￣','˘͈'):continue
            if style=='闪亮' and l not in ('✧','☆','★','✪','◕','❛','˃','≧','°','ﾟ'):continue
            if style in ('开心','软萌','喜欢','猫','招呼','学习','跳舞','吃喝','音乐','加油','害羞') and l in (';','；','•̥','T','Ｔ','╥','ಥ','◞','•́','ಠ','｀'):continue
            styles[style][expr]+=1
            if x==y and x in BLUSH and x not in ('=','o','꒦ິ'):
                cheeks[style][x+','+y]+=1
    def popular(counter,minimum):
        return [s for s,n in counter.most_common() if n>=minimum]
    parts=[popular(c,n) for c,n in zip((frames,eyes,mouths,hands,deco),(3,6,5,2,3))]
    combos=[s for s in popular(triples,2) if ' '.join(s.split()[::2]) in parts[1] and s.split()[1] in parts[2]]
    assert parsed[False]>0 and len(combos)>100 and len(set(combos)-set(
        t for line in read('poses.tsv') for t in line.split('\t')[3].split('|')))>80
    print('Parsed',sum(parsed.values()),'including',parsed[False],'from expansion. Triples',len(triples),'frequent',len(combos))
    print('Parts',*[len(c) for c in parts])
    seeds={name:style for style,names in SEEDS.items() for name in names.split()}
    poses=[]
    animals=set('猫猫打招呼 小熊抱抱 小兔挥手 小狗贴贴 猫猫撒娇'.split())
    props=set('掀桌 魔法棒 撒花 星星眼 递花 送心 干杯 写作业 吹泡泡 星光魔法'.split())
    for line in read('poses.tsv'):
        name,side,slots,faces,blush=line.split('\t')
        group='小动物' if name in animals else '道具与装饰' if name in props else '日常动作'
        poses.append((name,side,slots,seeds[name],group,faces.split('|'),blush.split('|')))
    for line in read('actions.tsv'):
        name,side,slots,style,group=line.split('\t')
        v=slots.split('|')
        poses.append((name,side,slots,style,group,[' '.join(v[4:7])],unique([v[3]+','+v[7],','])))
    result=[]
    for name,side,slots,style,group,faces,blush in poses:
        assert styles[style],style
        faces=unique(faces+[s for s,_ in styles[style].most_common(32)])
        if style not in ('哭哭','生气','惊讶','困惑'):
            blush=unique(blush+popular(cheeks[style],2)[:5])
        assert len(faces)*len(blush)>=10,name
        result.append('\t'.join((name,side,slots,'|'.join(faces),'|'.join(blush),group)))
    return result,['\t'.join(items) for items in parts+[combos]]
