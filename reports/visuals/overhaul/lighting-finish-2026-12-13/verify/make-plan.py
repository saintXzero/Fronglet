from pathlib import Path
import json
here=Path(__file__).resolve().parent
plan=[]
for resolution in ['1440x900','960x640']:
 folder=here.parent/resolution
 for item in json.loads((folder/'receipt.json').read_text(encoding='utf-8'))['captures']:
  plan.append({'folder':str(folder/'captures'),'name':item['name'],'hash':item['rawPixelHash']})
(here/'plan.json').write_bytes(json.dumps(plan).encode('utf-8'))
print('Prepared',len(plan),'saved-image pairs')
