#!/usr/bin/env python3
"""A home router that opens ports when asked (UPnP), as far as the mod uses one. For tests/upnp.sh, on a network of its own.

  router.py OWN_ADDRESS PUBLIC_ADDRESS

Like many routers it only hears searches sent to the UPnP group. It misses the first one, as if that got lost on the way.
Prints what it is asked for.
"""
import http.server
import re
import socket
import sys
import threading

ADDRESS, PUBLIC = sys.argv[1:]
GROUP, HTTP_PORT = "239.255.255.250", 49152
ROUTER = "urn:schemas-upnp-org:device:InternetGatewayDevice:1"
SERVICE = "urn:schemas-upnp-org:service:WANIPConnection:1"
DESCRIPTION = f"""<?xml version="1.0"?>
<root xmlns="urn:schemas-upnp-org:device-1-0"><device><deviceType>{ROUTER}</deviceType><deviceList><device><serviceList><service>
<serviceType>{SERVICE}</serviceType><controlURL>/control</controlURL></service></serviceList></device></deviceList></device></root>"""


class Handler(http.server.BaseHTTPRequestHandler):
    def reply(self, body):
        self.send_response(200)
        self.send_header("Content-Type", "text/xml")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body.encode())

    def do_GET(self):
        self.reply(DESCRIPTION)

    def do_POST(self):
        action = self.headers["SOAPACTION"].strip('"').split("#")[1]
        asked = re.findall(r"<New(\w+)>([^<]+)<", self.rfile.read(int(self.headers["Content-Length"])).decode())
        print(action, *(f"{name}={value}" for name, value in asked if name != "PortMappingDescription"), flush=True)
        answer = f"<NewExternalIPAddress>{PUBLIC}</NewExternalIPAddress>" if action == "GetExternalIPAddress" else ""
        self.reply('<?xml version="1.0"?><s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/"><s:Body>'
                   f'<u:{action}Response xmlns:u="{SERVICE}">{answer}</u:{action}Response></s:Body></s:Envelope>')

    def log_message(self, *_):
        pass


threading.Thread(target=http.server.HTTPServer((ADDRESS, HTTP_PORT), Handler).serve_forever, daemon=True).start()
group = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
group.bind((GROUP, 1900))
group.setsockopt(socket.IPPROTO_IP, socket.IP_ADD_MEMBERSHIP, socket.inet_aton(GROUP) + socket.inet_aton(ADDRESS))
print("ready", flush=True)
searches = 0
while True:
    message, sender = group.recvfrom(2048)
    if not message.startswith(b"M-SEARCH") or ROUTER.encode() not in message:
        continue
    searches += 1
    print("search", searches, flush=True)
    if searches > 1:
        group.sendto(f"HTTP/1.1 200 OK\r\nCACHE-CONTROL: max-age=1800\r\nEXT:\r\nLOCATION: http://{ADDRESS}:{HTTP_PORT}/description.xml\r\n"
                     f"SERVER: Linux UPnP/1.0 router/1.0\r\nST: {ROUTER}\r\nUSN: uuid:test::{ROUTER}\r\n\r\n".encode(), sender)
