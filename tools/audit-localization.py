"""Report untranslated static UI strings without changing source files."""
from pathlib import Path
import re, json, sys
sys.stdout.reconfigure(encoding='utf-8')
root=Path(__file__).resolve().parents[1]
sources=list((root/'src/StudentTesting.Client').glob('MainPage*.cs'))+list((root/'src/StudentTesting.Client/Services').glob('DemoWorkspace*.cs'))
catalog='\n'.join(p.read_text(encoding='utf-8-sig') for p in (root/'src/StudentTesting.Client/Services').glob('*Localization*.cs'))
known=set(re.findall(r'\["((?:[^"\\]|\\.)*)"\]\s*=',catalog))
known.update({'name@institution.edu','Examiq'})
found=set()
for p in sources:
 text=p.read_text(encoding='utf-8-sig')
 patterns=[r'(?:Text|Placeholder|Title)\s*=\s*"((?:[^"\\]|\\.)*)"',r'(?:PrimaryButton|SecondaryButton|Field|AddHero|AddNotice|AddFootnote|AddSectionCaption|InvalidOperationException|InvalidDataException)\(\s*"((?:[^"\\]|\\.)*)"']
 if '--all' in sys.argv:patterns=[r'"((?:[^"\\\r\n]|\\.)*)"']
 for pattern in patterns:
  found.update(re.findall(pattern,text))
for value in sorted(found-known):
 if re.search('[a-zA-Z]{3}',value) and not value.startswith('http') and ('--all' not in sys.argv or (' ' in value and not any(c in value for c in '{};[]') and not value.startswith((' =>',' ?',' :',');',',')))):print(value)
