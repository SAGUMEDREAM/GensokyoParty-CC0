# SPDX-License-Identifier: CC0-1.0
"""Print the independent fixture. Run with Python 3 from the repository root."""
import hashlib
import hmac
import json

SEED = bytes(range(32))
WORD_RANGE = 1 << 32
EXHAUSTED_COUNTER = (1 << 64) - 1


def raw(counter, seed=SEED):
    message = counter.to_bytes(8, "big")
    digest = hmac.new(seed, message, hashlib.sha256).digest()
    return {"counter": counter, "message": message.hex(), "digest": digest.hex(),
            "word": int.from_bytes(digest[:4], "big")}


def bounded(counter, bound):
    first = counter
    limit = (WORD_RANGE // bound) * bound
    samples = []
    while True:
        sample = raw(counter)
        samples.append(sample)
        counter += 1
        if sample["word"] < limit:
            return {"counter": first, "bound": bound, "limit": limit,
                    "samples": samples, "value": sample["word"] % bound,
                    "nextCounter": counter}


def main():
    rejection_bound = (1 << 31) + 1
    rejection = next(draw for counter in range(100)
                     if len((draw := bounded(counter, rejection_bound))["samples"]) > 1)
    dice = []
    counter = 0
    for _ in range(10):
        draw = bounded(counter, 6)
        dice.append({"value": draw["value"] + 1, "nextCounter": draw["nextCounter"]})
        counter = draw["nextCounter"]
    last = EXHAUSTED_COUNTER - 1
    # Pick a synthetic key whose last usable word exceeds the rejection limit.
    overflow_seed, overflow_sample = next(
        (key, sample) for byte in range(256)
        if (sample := raw(last, key := bytes([byte]) * 32))["word"] >= rejection_bound
    )
    fixture = {
        "algorithm": "hmac256-counter-v1",
        "seed": SEED.hex(),
        "raw": [raw(counter) for counter in
                (0, 1, 2, 3, 254, 255, 256, 0x0102030405060708, last)],
        "dice": dice,
        "bounded": [bounded(0, 1), bounded(0, WORD_RANGE), rejection],
        "rejectionAtExhaustion": {"seed": overflow_seed.hex(), "bound": rejection_bound,
                                  "sample": overflow_sample},
    }
    print(json.dumps(fixture, indent=2))


if __name__ == "__main__":
    main()
