"""Extract the picker snapshot locally, without executing any upstream JavaScript."""
import argparse
import json
import re
from pathlib import Path

from catalog import escape, invisible

def extract(folder):
    s = (folder/'data.sync.mjs').read_text(encoding='utf-8')
    encoded = s.split('export default JSON.parse(', 1)[1].strip().removesuffix(');')
    core = json.loads(json.loads(encoded))
    source = (folder/'animals.mjs').read_text(encoding='utf-8')
    animals = source.split('export const ANIMAL_DATA = {', 1)[1].split('};', 1)[0]
    rows = [(c['id'], item['g'], item['t']) for c in core['categories'] for item in c['items']]
    if len(rows) != 22364:
        raise ValueError('上游主库数量已变化，请先核对分类与来源')
    for line in animals.strip().splitlines():
        name, data = line.strip().rstrip(',').split(':', 1)
        rows.extend((name, 'animal', s) for s in json.loads(data))
    if len(rows) != 23670:
        raise ValueError('动物数据数量不符，请先核对来源说明')
    for slug, tags, raw in rows:
        if not re.fullmatch('[a-z]+',slug) or not re.fullmatch('[a-z,]*',tags):
            raise ValueError('未识别的分类或标签')
        yield '\t'.join((slug,tags,escape(invisible.sub('',raw).strip())))

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder',type=Path,help='kaomoji-picker-mcp/src')
    parser.add_argument('output',type=Path,help='输出 TSV 的路径')
    args=parser.parse_args()
    content=''.join(row+'\n' for row in extract(args.folder))
    args.output.write_text(content,encoding='utf-8',newline='\n')
