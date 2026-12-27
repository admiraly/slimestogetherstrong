#!/usr/bin/env python3
"""A bad internet connection: a UDP relay the guest connects through, with delay, jitter, spikes, loss, reordering and dropouts.

  badnet.py LISTEN_PORT HOST_PORT [--delay MS] [--jitter MS] [--spike MS] [--loss PERCENT] [--reorder PERCENT] [--seed N]

The numbers are for one direction; the defaults are a busy Starlink link. Each line on standard input is a dropout to start now,
in seconds: nothing gets through in either direction until it is over. Ends with its standard input.
"""
import argparse
import heapq
import os
import random
import selectors
import socket
import sys
import time

SPIKE_EVERY, SPIKE_FOR = 8.0, 0.4  # seconds: how often a direction gets slow, on average, and for how long


class Direction:
    """The delay of the packets going one way. They keep their order, apart from the share that is reordered."""

    def __init__(self, options):
        self.options = options
        self.last = self.spike_end = 0.0
        self.next_spike = time.monotonic() + random.expovariate(1 / SPIKE_EVERY)

    def due(self, now):
        o = self.options
        delay = o.delay + random.uniform(0, o.jitter)
        if now >= self.next_spike:
            self.spike_end = now + SPIKE_FOR
            self.next_spike = self.spike_end + random.expovariate(1 / SPIKE_EVERY)
        if now < self.spike_end:
            delay += o.spike
        due = max(now + delay / 1000, self.last)
        if random.uniform(0, 100) < o.reorder:
            return due + random.uniform(0.005, 0.04)  # the packets behind this one overtake it
        self.last = due
        return due


def log(message):
    print(f"[{time.strftime('%H:%M:%S')}] {message}", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("listen_port", type=int)
    parser.add_argument("host_port", type=int)
    parser.add_argument("--delay", type=float, default=15)
    parser.add_argument("--jitter", type=float, default=15)
    parser.add_argument("--spike", type=float, default=150)
    parser.add_argument("--loss", type=float, default=2)
    parser.add_argument("--reorder", type=float, default=2)
    parser.add_argument("--seed", type=int, default=1)
    options = parser.parse_args()
    random.seed(options.seed)

    selector = selectors.DefaultSelector()

    def open_socket(name):
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.setblocking(False)
        for size in (socket.SO_RCVBUF, socket.SO_SNDBUF):
            s.setsockopt(socket.SOL_SOCKET, size, 1 << 20)
        selector.register(s, selectors.EVENT_READ, name)
        return s

    public = open_socket(None)
    public.bind(("127.0.0.1", options.listen_port))
    selector.register(sys.stdin, selectors.EVENT_READ, "dropouts")

    to_host, to_guest = Direction(options), Direction(options)
    guests = {}  # each guest's address: the socket the host sees it as, as behind a router
    waiting = []  # packets on their way: (due, number, socket, address, data)
    number = passed = lost = 0
    dropout_end = None
    log(f"relaying port {options.listen_port} to {options.host_port}: {vars(options)}")

    while True:
        now = time.monotonic()
        while waiting and waiting[0][0] <= now:
            _, _, via, address, data = heapq.heappop(waiting)
            try:
                via.sendto(data, address)
            except OSError:
                pass  # nobody is listening there: on the internet that is one more lost packet
        if dropout_end is not None and now >= dropout_end:
            log(f"dropout over: {lost} packets lost and {passed} passed so far")
            dropout_end = None

        times = [t for t in (waiting[0][0] if waiting else None, dropout_end) if t is not None]
        for key, _ in selector.select(max(0, min(times) - now) if times else None):
            if key.data == "dropouts":
                lines = os.read(sys.stdin.fileno(), 4096)
                if not lines:
                    return
                for seconds in lines.split():
                    dropout_end = time.monotonic() + float(seconds)
                    log(f"dropout of {float(seconds):g} s")
                continue
            while True:
                try:
                    data, sender = key.fileobj.recvfrom(65535)
                except BlockingIOError:
                    break
                except OSError:
                    continue  # the other end refused an earlier packet
                if key.data is None:
                    if sender not in guests:
                        guests[sender] = open_socket(sender)
                        log(f"a guest from port {sender[1]}")
                    via, address, direction = guests[sender], ("127.0.0.1", options.host_port), to_host
                else:
                    via, address, direction = public, key.data, to_guest
                now = time.monotonic()
                if dropout_end is not None or random.uniform(0, 100) < options.loss:
                    lost += 1
                    continue
                passed += 1
                number += 1
                heapq.heappush(waiting, (direction.due(now), number, via, address, data))


if __name__ == "__main__":
    main()
