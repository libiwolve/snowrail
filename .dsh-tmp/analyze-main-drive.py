import csv,json,statistics,pathlib,sys
root=pathlib.Path(sys.argv[1]); data=root/'frames.csv'
if not data.exists(): data=root/'frames-partial.csv'
r=[{k:float(v) for k,v in x.items()} for x in csv.DictReader(data.open(encoding='utf-8-sig'))]
valid=[x for x in r if x['seconds']>=10]
def stats(key):
    a=sorted(x[key] for x in valid)
    return {'median':statistics.median(a),'p95':a[int((len(a)-1)*.95)],'max':max(a),'over100':sum(x>100 for x in a)}
keys=[k for k in ['entryMs','streamMs','detailMs','selectionMs','releaseMs','transferMs','uploadMaxMs','explicitPairMs'] if k in r[0]]
result={'input':data.name,'samples':len(r),'steadySamples':len(valid),'stats':{k:stats(k) for k in keys},'longestEntries':[],'scope':'Actual main-project editor. Source metadata states camera mode. No standalone FPS or controlled A/B claim.'}
for i,x in sorted(((i,x) for i,x in enumerate(r) if x['seconds']>=10),key=lambda ix:ix[1]['entryMs'],reverse=True)[:10]:
    result['longestEntries'].append({'current':x,'previousExplicitPairMs':r[i-1].get('explicitPairMs') if i else None,'gc0Change':x['gc0']-r[i-1]['gc0'] if i else None})
if 'lastMapFrame' in r[0]:
    result['cameraGapsAfterWarmup']=sum(x['lastMapFrame']!=x['frame']-1 or x['lastWindowFrame']!=x['frame']-1 for x in r[6:])
    result['simulationSeconds']=sum(x['deltaTime'] for x in r)
(root/'summary.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in result.items() if k!='longestEntries'},indent=2))
print('Slowest steady frame:',json.dumps(result['longestEntries'][0]))
