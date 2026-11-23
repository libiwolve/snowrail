"""Call the local authenticated Unity bridge without printing its credential."""
import base64
import json
import pathlib
import sys
import time
import websocket

project = pathlib.Path(__file__).resolve().parents[1]
token = (project / 'Library/McpUnity/bridge-token').read_text().strip()
settings = json.loads((project / 'ProjectSettings/McpUnitySettings.json').read_text(encoding='utf-8-sig'))
authorization = base64.b64encode(('mcp-unity:' + token).encode()).decode()
request_id = str(time.time_ns())
connection = websocket.create_connection(
    f"ws://localhost:{settings.get('Port', 8090)}/McpUnity", timeout=20,
    suppress_origin=True, header=['Authorization: Basic ' + authorization])
try:
    connection.send(json.dumps({'id': request_id, 'method': sys.argv[1],
                                'params': json.loads(sys.argv[2]) if len(sys.argv) > 2 else {}}))
    while True:
        response = json.loads(connection.recv())
        if str(response.get('id')) == request_id:
            print(json.dumps(response, ensure_ascii=True))
            break
finally:
    connection.close()
