from pathlib import Path
import json,math,heapq,statistics
root=Path(__file__).parents[2];p=root/'Project/snowrail/Assets/StreamingAssets'
world=json.loads((p/'map_winter304x216.json').read_text(encoding='utf-8'));cells={c['i']:c for c in world['cells']}
sites=json.loads((p/'settlement_winter304x216.json').read_text(encoding='utf-8'));rails=json.loads((p/'rail_winter304x216.json').read_text(encoding='utf-8'))
graph={}
def distance(a,b):return math.hypot(a['x']-b['x'],a['z']-b['z'])
for group in ['trunk','branches','loops','dead_ends']:
    for path in rails.get(group,[]):
        for a,b in zip(path['p'],path['p'][1:]):
            d=distance(cells[a],cells[b]);graph.setdefault(a,{})[b]=d;graph.setdefault(b,{})[a]=d
inhabited=[c for c in sites['centers'] if c['lv']<=5 and not c.get('lost',False)]
attachment={s['i']:min(graph,key=lambda i:distance(cells[i],cells[s['i']])) for s in inhabited}
nearest=[]
for s in inhabited:
    origin=attachment[s['i']];targets={v:k for k,v in attachment.items() if k!=s['i']};queue=[(0,origin)];seen=set()
    while queue:
        d,i=heapq.heappop(queue)
        if i in seen:continue
        seen.add(i)
        if i in targets:
            nearest.append({'site':s['i'],'next_nearest':targets[i],'rail_polyline_units':round(d,2),'seconds_at_prototype_8':round(d/8,2),'snap_units':round(distance(cells[s['i']],cells[origin]),2)});break
        for j,w in graph[i].items():
            if j not in seen:heapq.heappush(queue,(d+w,j))
report={'grid':[world['cols'],world['rows']],'cells':len(cells),'map_span_units':[round(max(c['x'] for c in cells.values())-min(c['x'] for c in cells.values()),2),round(max(c['z'] for c in cells.values())-min(c['z'] for c in cells.values()),2)],'centers':len(sites['centers']),'inhabited_centers_excluding_endpoints':len(inhabited),'lost_centers':sum(bool(c.get('lost')) for c in sites['centers']),'scatter':len(sites.get('scatter',[])),'nearest_inhabited_by_rail':nearest,'median_nearest_route_units':statistics.median(v['rail_polyline_units'] for v in nearest),'note':'Diagnostic shortest paths over original XZ rail polylines; ignores stations, braking and smoothing. Not actual journey timing or required route sequence.'}
(Path(__file__).parent/'map-audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(report,ensure_ascii=False,indent=2))
