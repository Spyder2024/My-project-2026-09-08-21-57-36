"""Smoke test for server environment and package imports."""
import numpy as np
import pytest
import sys


def test_python_version():
    """Verify running on Python 3.12+."""
    assert sys.version_info >= (3, 12), f"Expected Python 3.12+, got {sys.version}"


def test_numpy_available():
    """Verify NumPy is installed and operational."""
    arr = np.zeros((2, 4), dtype=np.float32)
    assert arr.shape == (2, 4)
    assert arr.dtype == np.float32


def test_tinygpt_package_import():
    """Verify tinygpt package root can be imported."""
    import tinygpt
    assert tinygpt is not None
