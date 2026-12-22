from pathlib import Path
import json,sys

from manifest_media import with_media_urls

root=Path(__file__).resolve().parents[1]
plugins=[];seen=set()
manifest_updates = {}
files = list((root/'plugins').glob('*/manager/manifest.json')) + list((root/'vehicles').glob('*/manager/manifest.json'))
for file in sorted(files, key=lambda path: path.relative_to(root).as_posix()):
 original = json.loads(file.read_text(encoding='utf-8-sig'))
 m = original.copy()
 m.setdefault('type','plugin')
 if m['type'] not in ['plugin','vehicle']:raise ValueError('Invalid package type')
 if m['type']=='vehicle':
  for k,v in {'author':'','website':'','readmeRu':'','readmeEn':'','preview':'','manifestVersion':1,'size':0,'updatedAt':0,'codeberg':{}}.items():m.setdefault(k,v)
 if m['type']=='vehicle' and m.get('guid')!='vehicle.'+m.get('prefab',''):raise ValueError('Invalid vehicle identity')
 for key in ['manifestVersion','name','guid','author','version','platforms','github','codeberg','size','updatedAt','website','readmeRu','readmeEn','preview']:
  if key not in m:raise ValueError(f'{file}: missing {key}')
 if m['manifestVersion'] != 1:raise ValueError('Unsupported manifest version')
 if any(type(m[k]) is not int or m[k] < 0 for k in ['size','updatedAt']):raise ValueError('Invalid size/timestamp')
 if any(not isinstance(m[k],str) or not m[k].strip() for k in (['name','guid','version'] if m['type']=='vehicle' else ['name','guid','author','version','website','readmeRu','readmeEn'])):raise ValueError('Empty metadata')
 if m['guid'].lower() in seen:raise ValueError('Duplicate GUID: '+m['guid'])
 seen.add(m['guid'].lower())
 if not m['platforms'] or not set(m['platforms']) <= {'universal','win','linux','macos'}:raise ValueError('Invalid platforms')
 if 'universal' in m['platforms'] and len(m['platforms'])!=1:raise ValueError('Mixed universal platforms')
 if m['type']=='vehicle' and 'universal' in m['platforms']:raise ValueError(f'{file}: vehicle platforms must be explicit')
 if any(not (m['github'].get(p) or (m['type']=='vehicle' and m['github'].get('universal'))) for p in m['platforms']):raise ValueError(f'{file}: missing primary download')
 for key in ['apiProtocolVersion','pluginProtocolVersion']:
  if m.get(key) is not None and (type(m[key]) is not int or m[key]<1):raise ValueError('Invalid '+key)
 if m.get('featureLevel') is not None and m['featureLevel'] not in ['ServerOnly','ClientOptional','ClientRequired','ClientOnly']:raise ValueError('Invalid featureLevel')
 entry={k:m[k] for k in ['name','guid','author','version','platforms']}|{'manifest':file.relative_to(root).as_posix(),'type':m['type'],'minimumBclVersion':m.get('minimumBclVersion','')}
 entry.update({k:m[k] for k in ['featureLevel','apiProtocolVersion','pluginProtocolVersion'] if m.get(k) is not None})
 plugins.append(entry)
 if '--index-only' not in sys.argv:
  normalized = with_media_urls(original)
  if normalized != original:
   manifest_updates[file] = json.dumps(normalized, ensure_ascii=False, indent=2) + '\n'
text=json.dumps({'version':1,'plugins':plugins},ensure_ascii=False,indent=2)+'\n'
target=root/'pluginsdb.json'
if '--check' in sys.argv:
 if manifest_updates:raise SystemExit('Manager manifests contain relative media paths')
 if not target.exists() or target.read_text(encoding='utf-8')!=text:raise SystemExit('pluginsdb.json is stale')
else:
 for file, updated in manifest_updates.items():
  file.write_text(updated, encoding='utf-8')
 target.write_text(text,encoding='utf-8')
print(f'{len(plugins)} plugins validated')
