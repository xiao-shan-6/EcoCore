# -*- coding: utf-8 -*-
"""调用 edge-tts 生成单句中文配音（神经网络语音）。

用法: python tts.py <voice> <rate> <pitch> <text> <out.mp3>
"""
import asyncio
import sys

import edge_tts


async def main() -> None:
    voice, rate, pitch, text, out = sys.argv[1:6]
    comm = edge_tts.Communicate(text, voice, rate=rate, pitch=pitch)
    await comm.save(out)


if __name__ == "__main__":
    asyncio.run(main())
