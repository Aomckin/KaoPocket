"""Offline merge. Never run code from the imported dataset."""
import gzip
import re
import unicodedata as ud
from collections import Counter

tiers = ['简约', '日常', '精致', '华丽', '字符画']
mapping = dict(happy='ureshii', love='suki', shy='tereru', sad='cry', cry='tears',
               angry='okoru', surprise='bikkuri', sleepy='nemui', eat='mogumogu', cheer='ouen')
features = dict(heart='爱心 比心', animal='动物', sparkle='星光 闪亮', music='音符 音乐',
                crying='眼泪 流泪', flower='花花 小花', shy='脸红 害羞', weapon='武器')
pets = set('bear rabbit pig duck bird fish cat dog'.split())
invisible = re.compile(r'[\x00-\x09\x0b-\x1f\x7f-\x9f\u00ad\u200b\u200e\u200f\u202a-\u202e\u2060-\u206f\ufeff]')

def decode(s):
    return re.sub(r'\\([\\n])', lambda m:'\n' if m[1]=='n' else '\\', s)

def escape(s):
    return s.replace('\\', '\\\\').replace('\n', '\\n')

def identity(s):
    # Keep the internal spacing of multiline art and the width of eyes/mouth.
    if '\n' in s:
        return s
    return re.sub(r'[\s\ufe0e\ufe0f]', '', ud.normalize('NFC', invisible.sub('',s)))

speech = re.compile(r'[\u3040-\u30ff\uff66-\uff9f\u3400-\u9fff]|[a-zA-Z]{3,}')
def grade(s):
    if '\n' in s:
        return 4
    marks = sum(ud.category(c) in ('Mn','Me') for c in s)
    deco = sum(c in '♡♥★☆✧✿♪♬✶❀･ﾟ⋆°' for c in s)
    size = len(s)
    if size>21 or marks>=4 or deco>=5 or any(ord(c)>65535 for c in s):
        return 3
    if size>13 or marks or deco>=2:
        return 2
    if size<=7 and not deco and not any(c in '｡๑˶ฅᐢ' for c in s):
        return 0
    return 1

def merge(read, groups, tags):
    rows = {}
    variants = {}
    def add(raw, cats, label, keywords, base=False):
        key = identity(raw)
        if not key:
            return
        if key not in rows:
            rows[key] = (raw, label, {}, {}, base)
        text, _, slugs, words, _ = rows[key]
        if raw!=text and base:
            variants[raw] = text
        slugs.update(dict.fromkeys(cats))
        words.update(dict.fromkeys(keywords))
    original = read('faces.tsv')
    source = read('picker.tsv')
    assert len(original)==1708 and len(source)==23670
    for row in original:
        raw,cats,rawtags,reading,extra = row.split('\t')
        labels = [tags[t] for t in rawtags.split()]
        if extra!='-':
            labels.append(extra.split())
        add(decode(raw), cats.split(), labels[-1][0],
            [reading]+[w for vals in labels for w in vals], True)
    for row in source:
        category,decor,raw = row.split('\t')
        text = invisible.sub('',decode(raw)).strip()
        assert '\n' not in text and len(text.encode('utf-16le'))<=320
        slug = mapping.get(category,category)
        cats = [slug]
        if slug in pets:
            cats.append('animal')
        hints = [features[t] for t in decor.split(',') if t]
        add(text,cats,groups[slug][0],hints)
    assert len(groups)<64 and len(rows)<65536
    def rank(row):
        s=row[0]
        if row[4]:
            return (0,)
        return (1,bool(speech.search(s)),grade(s)>=3,not 5<=len(s)<=15)
    result=[]
    for s,label,slugs,words,base in sorted(rows.values(),key=rank):
        assert len(s.encode('utf-16le'))<=320 and s
        level=grade(s)
        traits=['带字' if speech.search(s) else '纯表情']
        if level<3 and not speech.search(s) and 5<=len(s)<=16 and re.search(r'[ωᴗᵕ‿◡⌒˙ε๑ᴥฅᗜʕ⊙◕≧≦＾˘´ᵔ•눈▽∀Дᐢヮ]',s):
            traits.append('精选')
        labels=list(dict.fromkeys([label]+[v for k in slugs for v in groups[k]]+
                                  list(' '.join(words).split())+[tiers[level]]+traits))
        result.append((s,label,slugs,labels,level,base))
    print('Selected',sum('精选' in r[3] for r in result))
    print('Source',len(original)+len(source),'unique',len(result),'merged',len(original)+len(source)-len(result),
          'categories',len(groups),'grades',sorted(Counter(r[4] for r in result).items()))
    return result,variants

def write_desktop(path, rows, variants, groups, postings, codes):
    # Keep large repeated keyword sets and posting lists interned in both clients.
    masks={k:1<<n for n,k in enumerate(groups,1)}
    keywords={}
    positions={r[0]:i for i,r in enumerate(rows)}
    def lines():
        yield '%d %d %d'%(len(rows),len(groups),len(postings))
        for text,label,cats,words,tier,_ in rows:
            word_id=keywords.setdefault(' '.join(words),len(keywords))
            yield '\t'.join((escape(text),label,str(sum(masks[k] for k in cats)),str(tier),str(word_id)))
        yield str(len(keywords))
        yield from keywords
        for order in postings:
            yield ','.join(map(str,order))
        for key,value in variants.items():
            yield escape(key)+'\t'+str(positions[value])
    with path.with_name('catalog.gz').open('wb') as stream, gzip.GzipFile(filename='',fileobj=stream,mode='wb',mtime=0) as f:
        for line in lines():
            f.write((line+'\n').encode('utf-8'))
    path.write_text(''.join('%s %d\n'%(k,v) for k,v in codes.items()),encoding='utf-8',newline='\n')
