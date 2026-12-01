"""Source-tree entry point for the acceptance drivers."""
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from spirestage.client import Client

__all__ = ["Client"]
