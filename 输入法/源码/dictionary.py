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

faces = []
index = defaultdict(dict)
for n,line in enumerate(read('faces.tsv')):
    literal, cats, raw_tags, _, extra = line.split('\t')
    text = re.sub(r'\\([\\n])',lambda m:'\n' if m[1]=='n' else '\\',literal)
    terms = [groups[g] for g in cats.split()] + [tags[t] for t in raw_tags.split()]
    if extra != '-': terms.append(extra.split())
    label = terms[-1][0]
    faces.append((text,label))
    for term in terms:
        for word in term:
            for code in codes(word):
                if not re.fullmatch('@?[a-z]{1,32}',code): continue
                rank = 0 if text==custom.get(code) else 1 if word==label else 2
                index[code][n] = min(index[code].get(n,3),rank)
    for code in ('ym','yan','quanbu','yanwenzi'):
        index[code][n] = 1
    if '\n' in text:
        index['duohang'][n] = 1
assert len(faces)==len(set(t for t,_ in faces))==1708
assert len(index['duohang'])==47
for phrase,expected in [('委屈','wwqu'),('抱抱','bcbc'),('开心','kdxb'),('掀桌','xmvo'),('生气','ugqi'),
                        ('惊讶','jkya'),('晚安','wjan'),('爱心','aixb'),('小熊','xnxs'),('吃饭','iifj')]:
    assert '@'+expected in codes(phrase),(phrase,codes(phrase))
assert index['@wwqu'] and index['@wwqv'] and index['@bcbc']
if len(sys.argv)>2:
    with Path(sys.argv[2]).open('w',encoding='utf-8',newline='\n') as f:
        for code,values in sorted(index.items()):
            if len(values)<len(faces):
                print(code,','.join(map(str,sorted(values,key=lambda n:values[n]))),file=f)
def quote(s):
    return 'L' + json.dumps(s,ensure_ascii=False)

def write_poses(f):
    # Keep the same gestures as the desktop editor. Validate every possible
    # combination before emitting the components used by the native IME.
    all_text = set()
    poses = []
    for i,line in enumerate(read('poses.tsv')):
        name,inside,parts,expressions,blush=line.split('\t')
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
    assert len(poses)>=10 and '@svji' in codes('随机') and 'suiji' in codes('随机')
    print('static const Gesture actions[]={',*poses,'};',sep='\n',file=f)
    print('Actions:',len(poses),'distinct generated expressions:',len(all_text))

with Path(sys.argv[1]).open('w',encoding='utf-8',newline='\n') as f:
    write_poses(f)
    print('static const Entry entries[] = {',file=f)
    for value,title in faces:
        print('{'+quote(value.replace('\n','\r\n'))+','+quote(title)+'},',file=f)
    print('};\nstatic const unsigned short hits[] = {',file=f)
    start=0
    mapping=[]
    for code,values in sorted(index.items()):
        order=sorted(values,key=lambda n:values[n])
        print(','.join(map(str,order))+',',file=f)
        mapping.append('{"%s",%d,%d},'%(code,start,len(order)))
        start += len(order)
    print('};\nstatic const Lookup table[]={',*mapping,'};',sep='\n',file=f)
print('Faces:',len(faces),'codes:',len(index),'matches:',start)
