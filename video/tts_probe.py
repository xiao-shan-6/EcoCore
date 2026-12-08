import asyncio, sys, edge_tts

async def main():
    voice = sys.argv[1]; text = sys.argv[2]; out = sys.argv[3]
    c = edge_tts.Communicate(text, voice, rate="+6%", pitch="-1Hz")
    await c.save(out)
    print("OK", out)

asyncio.run(main())
