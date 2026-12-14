"""The sample app as a test sees it: the dt-* tools of its DevFlow agent (samples/SampleApp.Maui/DevFlow), over HTTP."""

import http.client
import json
import time
import urllib.error
import urllib.request

LEASE = "eng-device-tests"


class AppError(Exception):
    """The app answered with an error, or not at all."""


class LeaseLost(AppError):
    """Another client may change the app right now."""


class Node:
    """A part of the grid as Core describes it: role, name and bounds in DIPs from the grid's corner."""

    def __init__(self, data):
        self.__dict__.update(data)
        self.states = set(data["states"].split(", "))
        self.actions = set(data["actions"].split(", "))

    @property
    def center(self):
        return self.x + self.width / 2, self.y + self.height / 2

    def __repr__(self):
        return f"{self.role} '{self.name}' at {self.x:.0f},{self.y:.0f} {self.width:.0f}x{self.height:.0f}"


class App:
    def __init__(self, port):
        self.port = port

    def call(self, tool, body=None, get=False, timeout=60):
        try:
            return self.send(f"ext/com.kumikoui.sample/{tool}", None if get else body or {}, timeout)
        except LeaseLost:
            # The agent lets one client at a time change the app, for 10 s after its last claim
            self.lease("claim")
            return self.send(f"ext/com.kumikoui.sample/{tool}", None if get else body or {}, timeout)

    def lease(self, action):
        """Claims or releases the agent's right to change the app; eng/devflow does the same under its own name."""
        self.send("agent/lease", {"action": action, "force": True, "leaseId": LEASE, "holderKind": "cli", "label": LEASE}, 30)

    def send(self, path, body, timeout):
        data = None if body is None else json.dumps(body).encode()
        request = urllib.request.Request(f"http://127.0.0.1:{self.port}/api/v1/{path}", data=data,
                                         headers={"content-type": "application/json", "X-DevFlow-Lease": LEASE})
        try:
            with urllib.request.urlopen(request, timeout=timeout) as response:
                return json.loads(response.read())
        except urllib.error.HTTPError as error:
            text = error.read().decode(errors="replace")
            raise (LeaseLost if '"reason":"lease"' in text.replace(" ", "") else AppError)(f"{path}: {text[:2000]}") from None
        except (OSError, ValueError, http.client.HTTPException) as error:
            raise AppError(f"{path}: {error}") from None

    def is_alive(self):
        try:
            self.call("page", get=True, timeout=10)
            return True
        except AppError:
            return False

    def open(self, **options):
        """Opens the test page and waits until its grid is laid out."""
        self.call("dt-open", options)
        return self.wait(lambda s: s["screen"]["width"] > 0 and s["screen"]["density"] > 0 and s["rowCount"] > 0 and s["appVisible"],
                         "the test page is laid out", 60)

    def set(self, column=None, **props):
        body = {"props": props}
        if column:
            body["column"] = column
        self.call("dt-set", body)

    def do(self, action, **arguments):
        return self.call("dt-do", {"action": action, **arguments})

    def state(self):
        return self.call("dt-state", get=True)

    def nodes(self):
        return [Node(data) for data in self.call("dt-nodes", get=True)["nodes"]]

    def node(self, role, name=None, **match):
        """The first node with this role and, if given, this name (or a name that a predicate accepts)."""
        nodes = self.nodes()
        for node in nodes:
            if node.role != role or any(getattr(node, key) != value for key, value in match.items()):
                continue
            if name is None or (name(node.name or "") if callable(name) else node.name == name):
                return node
        known = ", ".join(repr(n) for n in nodes if n.role == role)[:1500]
        raise AssertionError(f"the grid has no {role} {name if not callable(name) else ''} {match or ''}; it has: {known}")

    def cell(self, row, header):
        """The cell of a header's column in data row `row` (0 is the first row below the headers)."""
        column = self.node("ColumnHeader", lambda n: n.split(",")[0] == header).column
        nodes = self.nodes()
        headers = {n.row for n in nodes if n.role == "ColumnHeader"}
        return self.node("Cell", row=row + max(headers) + 1, column=column)

    def log(self, clear=False):
        return self.call("dt-log", {"clear": clear})

    def events(self, name):
        return [event["detail"] for event in self.log()["events"] if event["name"] == name]

    def texts(self):
        return self.call("dt-texts", get=True)["texts"]

    def wait(self, predicate, what, seconds=20):
        """Polls the state until the predicate holds, and returns that state."""
        return wait_for(self.state, predicate, what, seconds)

    def wait_event(self, name, predicate=lambda detail: True, seconds=20):
        return wait_for(lambda: self.events(name), lambda found: any(predicate(d) for d in found), f"event {name}", seconds)

    def settle(self, seconds=20):
        """Waits until nothing moves any more: the same offsets and zoom twice, and no frame pending."""
        last = []

        def still(state):
            now = [state["scroll"], state["zoom"], state["columns"], state["rowCount"]]
            same = now == last[-1:][0] if last else False
            last.append(now)
            return same and not state["isAnimating"]

        return self.wait(still, "the grid is at rest", seconds)


def wait_for(read, predicate, what, seconds=20, pause=0.1):
    """Polls until the predicate accepts a value, and returns it; fails with the last value when the time is up."""
    end = time.monotonic() + seconds
    value = error = None
    while True:
        try:
            value = read()
            error = None
            if predicate(value):
                return value
        except AppError as problem:
            error = problem
        if time.monotonic() > end:
            last = error or json.dumps(value, default=str)[:1500]
            raise AssertionError(f"waited {seconds} s for: {what}; last: {last}")
        time.sleep(pause)
