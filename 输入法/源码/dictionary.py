"""Compile the desktop dictionary into a static, read-only TSF index."""
import json, sys, re
import itertools
from pathlib import Path
from functools import lru_cache
from collections import defaultdict
from pypinyin import lazy_pinyin

src = Path(__file__).resolve().parents[2] / '源码'

def read(file):
    return (src / file).read_text(encoding='utf-8-sig').splitlines()

def aliases(file):
    return {key: values for key, *values in (line.split() for line in read(file))}

groups, tags = aliases('categories.txt'), aliases('tags.txt')
custom = {
    'weiqu': '(◞‸◟)', 'wq': '(◞‸◟)', 'shiluo': '(◞‸◟)',
    'baobao': '(づ｡◕‿‿◕｡)づ', 'bb': '(づ｡◕‿‿◕｡)づ',
    'xianzhuo': '(╯°□°)╯︵ ┻━┻','xz': '(╯°□°)╯︵ ┻━┻',
    'moyu': '_(:3」∠)_','kaixin':'o(≧∇≦)o','kx':'o(≧∇≦)o',
    'xiong':'ʕ•ᴥ•ʔﾉ', 'mao':'(=•ω•=)'
}

# 小鹤双拼的声母和韵母键位。完整音节来自中文词，避免切分拼音串时产生歧义。
initials={'zh':'v','ch':'i','sh':'u'}
finals={rime:key for key,items in {
    'q':'iu','w':'ei','r':'uan','t':'ue ve','y':'un','o':'uo','p':'ie',
    's':'ong iong','d':'ai','f':'en','g':'eng','h':'ang','j':'an','k':'ing uai',
    'l':'iang uang','z':'ou','x':'ia ua','c':'ao','v':'ui','b':'in','n':'iao','m':'ian'
}.items() for rime in items.split()}

def fly(unit):
    if unit[0] in 'aoe':
        return unit if len(unit)==2 else unit[0]+finals.get(unit,unit)
    head=unit[:2] if unit[:2] in initials else unit[:1]
    tail=unit[len(head):]
    return initials.get(head,head)+finals.get(tail,tail)

def fly_spellings(units):
    alternatives = [[fly(s),s[0]+'v'] if s in ['ju','qu','xu','yu'] else [fly(s)] for s in units]
    return [''.join(c) for c in itertools.product(*alternatives)]

@lru_cache(None)
def codes(label):
    if label.isascii():
        return [label.lower()] if label.isalpha() else []
    units = lazy_pinyin(label,errors='ignore')
    if not units: return []
    full=''.join(units)
    for key in fly_spellings(units):
        if full in custom: custom['@'+key]=custom[full]
    return [full, ''.join(u[0] for u in units)] + ['@'+key for key in fly_spellings(units)]

import catalog
rows,variants = catalog.merge(read,groups,tags)
faces=[(r[0],r[1]) for r in rows]
index = defaultdict(dict)
for n,(text,label,cats,terms,tier,base) in enumerate(rows):
    for word in terms:
        for code in codes(word):
            if not re.fullmatch('@?[a-z]{1,32}',code): continue
            rank = 0 if text==custom.get(code) else (1 if word==label else 2) + (0 if base else 2)
            index[code][n] = min(index[code].get(n,5),rank)
    for code in ('ym','yan','quanbu','yanwenzi'):
        index[code][n] = 1
    if '\n' in text:
        index['duohang'][n] = 1
assert len(faces)==len(set(t for t,_ in faces))
assert len(index['duohang'])==47
for phrase,expected in [('委屈','wwqu'),('抱抱','bcbc'),('开心','kdxb'),('掀桌','xmvo'),('生气','ugqi'),
                        ('惊讶','jkya'),('晚安','wjan'),('爱心','aixb'),('小熊','xnxs'),('吃饭','iifj')]:
    assert '@'+expected in codes(phrase),(phrase,codes(phrase))
assert index['@wwqu'] and index['@wwqv'] and index['@bcbc']
postings={}
lookup={}
for code,values in sorted(index.items()):
    order=tuple(sorted(values,key=values.get))
    lookup[code]=postings.setdefault(order,len(postings))
if len(sys.argv)>2:
    catalog.write_desktop(Path(sys.argv[2]),rows,variants,groups,postings,lookup)
def quote(s):
    return 'L' + json.dumps(s,ensure_ascii=False).replace('?',r'\?')

from generator import derive
recipes,components=derive(rows,read)
if len(sys.argv)>2:
    for filename,lines in [('recipes.tsv',recipes),('parts.tsv',components)]:
        (src/filename).write_text(''.join(line+'\n' for line in lines),encoding='utf-8',newline='\n')

def write_poses(f):
    # Keep the same gestures as the desktop editor. Validate every possible
    # combination before emitting the components used by the native IME.
    all_text = set()
    poses = []
    for i,line in enumerate(recipes):
        name,inside,parts,expressions,blush,group=line.split('\t')
        v=parts.split('|')
        assert len(v)==11 and inside in ('L','R','-')
        left=v[0]+(v[2]+v[1] if inside=='L' else v[1]+v[2])
        right=(v[9]+v[8] if inside=='R' else v[8]+v[9])+v[10]
        faces=expressions.split('|')
        cheeks=blush.split('|')
        assert all(len(s.split(' '))==3 for s in faces)
        assert all(len(s.split(','))==2 for s in cheeks)
        assert ' '.join(v[4:7]) in faces and v[3]+','+v[7] in cheeks
        for eyes in faces:
            for pair in cheeks:
                a,b=pair.split(',')
                value=left+a+eyes.replace(' ','')+b+right
                assert len(value.encode('utf-16-le'))<128 and value not in all_text,value
                all_text.add(value)
        print('static const wchar_t* const faces%d[]={'%i+
            ','.join(quote(s.replace(' ','')) for s in faces)+'};',file=f)
        print('static const Blush blush%d[]={'%i+
            ','.join('{'+','.join(quote(item) for item in pair.split(','))+'}' for pair in cheeks)+'};',file=f)
        poses.append('{%s,%s,%s,faces%d,%d,blush%d,%d},'%
            (quote(name),quote(left),quote(right),i,len(faces),i,len(cheeks)))
    assert 10<=len(poses)<=64 and '@svji' in codes('随机') and 'suiji' in codes('随机')
    print('static const Gesture actions[]={',*poses,'};',sep='\n',file=f)
    # Bind a theme to pose names, never to the order of rows in the editor.
    families = {
        '开心 高兴 开心死了 欢呼 兴奋': '欢呼 开心转圈 撒花 跳舞 举手比耶 拍拍手',
        '抱抱 拥抱 想抱抱 安慰 贴贴': '抱抱 小熊抱抱 送心',
        '猫猫 猫咪 小猫 猫': '猫猫打招呼 猫猫撒娇 猫爪比心',
        '撒娇 可爱 卖萌': '猫猫撒娇 捧脸 送心 小兔挥手 蝴蝶结 兔兔举手 伸懒腰',
        '华丽 魔法 闪亮': '魔法棒 星光魔法 星星眼 撒花 小天使 送星星',
        '动物 小动物': '小狗贴贴 猫猫打招呼 小熊抱抱 小兔挥手 小狗举爪 兔兔举手 小熊挥爪',
        '难过 委屈 哭哭 不开心': '委屈落泪 哭哭求抱',
        '生气 愤怒': '掀桌 生气跺脚',
        '跳舞 摇摆 蹦迪': '跳舞 摇摆 开心转圈 蹦迪',
        '困了 睡觉 晚安 瞌睡': '打瞌睡 做美梦',
        '吃喝 吃饭 美食': '吃蛋糕 喝茶 吃拉面',
        '学习 工作 写作业': '写作业 记笔记 敲键盘',
        '加油 鼓励': '举起双拳 元气加油 拍拍手',
        '唱歌 音乐': '唱歌 蹦迪',
        '飞奔 奔跑': '飞奔',
        '害羞 挠头': '害羞挠头',
        '惊讶 吃惊': '大吃一惊',
        '困惑 疑惑': '摊手 满脸问号',
        '道具': '魔法棒 写作业 递花 干杯 吹泡泡',
        '喜欢 比心 爱心 表白': '送心 递花 捧脸 贴贴爱心 猫爪比心',
        '挥手 打招呼 你好': '打招呼 小兔挥手 猫猫打招呼',
    }
    names=[line.split('\t')[0] for line in recipes]
    assert len(set(names))==len(names)
    theme_codes={}
    for words,actions in families.items():
        mask=sum(1<<names.index(action) for action in actions.split())
        for word in words.split():
            for code in codes(word):
                if code.startswith('@') or code==codes(word)[0]:
                    assert theme_codes.setdefault(code,mask)==mask
    print('static const Theme themes[]={',file=f)
    for code,mask in sorted(theme_codes.items()):
        print('{"%s",%dULL},'%(code,mask),file=f)
    print('};',file=f)
    print('Actions:',len(poses),'distinct generated expressions:',len(all_text))

with Path(sys.argv[1]).open('w',encoding='utf-8',newline='\n') as f:
    write_poses(f)
    print('static const Entry entries[] = {',file=f)
    for value,title in faces:
        print('{'+quote(value.replace('\n','\r\n'))+','+quote(title)+'},',file=f)
    # Match the ordinal UTF-16 comparison used by wcscmp in Windows.
    order=sorted(range(len(faces)),key=lambda n:faces[n][0].replace('\n','\r\n').encode('utf-16-be'))
    print('};\nstatic const unsigned short byText[]={'+','.join(map(str,order))+'};',file=f)
    print('static const unsigned short hits[] = {',file=f)
    start=0
    offsets=[]
    for order in postings:
        print(','.join(map(str,order))+',',file=f)
        offsets.append((start,len(order)))
        start+=len(order)
    mapping=['{"%s",%d,%d},'%(code,*offsets[i]) for code,i in lookup.items()]
    print('};\nstatic const Lookup table[]={',*mapping,'};',sep='\n',file=f)
print('Faces:',len(faces),'codes:',len(index),'shared lists:',len(offsets),'matches:',start)
