"""A scripted body's packets into a recording: python record_script.py blade_cuts 36 out.jsonl [more fake_sender arguments]"""
import os
import socket
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
SERVICE = os.path.join(HERE, "..", "..", "..", "motion-service-py")
script, seconds, out = sys.argv[1], float(sys.argv[2]), sys.argv[3]
s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
s.bind(("127.0.0.1", 0))
s.settimeout(0.5)
port = s.getsockname()[1]
p = subprocess.Popen([os.path.join(SERVICE, ".venv", "Scripts", "python.exe") if os.path.exists(os.path.join(SERVICE, ".venv")) else sys.executable, "fake_sender.py", "--script", script, "--port", str(port), "--video-control-port", str(port + 1), *sys.argv[4:]],
                     cwd=SERVICE, stdout=subprocess.DEVNULL)
end = time.time() + seconds
n = 0
with open(out, "w") as f:
    while time.time() < end:
        try:
            f.write(s.recv(65536).decode().strip() + "\n")
            n += 1
        except socket.timeout:
            pass
p.kill()
print(out, n, "packets")
