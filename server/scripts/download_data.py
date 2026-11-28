import os
import urllib.request

DATA_URL = "https://raw.githubusercontent.com/karpathy/char-rnn/master/data/tinyshakespeare/input.txt"
DATA_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "data")
DATA_FILE = os.path.join(DATA_DIR, "tiny_shakespeare.txt")

def download_data() -> str:
    os.makedirs(DATA_DIR, exist_ok=True)
    if not os.path.exists(DATA_FILE) or os.path.getsize(DATA_FILE) == 0:
        print(f"Downloading Tiny Shakespeare dataset from {DATA_URL}...")
        urllib.request.urlretrieve(DATA_URL, DATA_FILE)
        print(f"Downloaded to {DATA_FILE} ({os.path.getsize(DATA_FILE)} bytes).")
    else:
        print(f"Dataset already exists at {DATA_FILE} ({os.path.getsize(DATA_FILE)} bytes).")
    return DATA_FILE

if __name__ == "__main__":
    download_data()
