package com.kumikoui.devicetests;

import android.app.Activity;
import android.app.Instrumentation;
import android.app.UiAutomation;
import android.accessibilityservice.AccessibilityServiceInfo;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.graphics.Rect;
import android.net.LocalServerSocket;
import android.net.LocalSocket;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.view.InputDevice;
import android.view.InputEvent;
import android.view.KeyCharacterMap;
import android.view.KeyEvent;
import android.view.MotionEvent;
import android.view.accessibility.AccessibilityEvent;
import android.view.accessibility.AccessibilityNodeInfo;
import android.view.accessibility.AccessibilityWindowInfo;
import android.view.inputmethod.InputConnection;
import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.FutureTask;
import java.util.concurrent.TimeUnit;
import org.json.JSONArray;
import org.json.JSONObject;

/**
 * Answers one JSON request per line on the abstract socket "kumiko-driver" until it is told to quit. Every command is a
 * thin layer over a platform API; the checks are in Python (eng/device-tests/maui).
 */
public final class Driver extends Instrumentation {
    private static final int STEP_MS = 8;

    private UiAutomation automation;
    private final List<JSONObject> events = new ArrayList<>();
    // The same node keeps its number for as long as Android says it is the same node: identity checks rest on this.
    private final Map<AccessibilityNodeInfo, Integer> numbers = new HashMap<>();
    private final Map<Integer, AccessibilityNodeInfo> nodes = new HashMap<>();

    @Override
    public void onCreate(Bundle arguments) {
        super.onCreate(arguments);
        start();
    }

    @Override
    public void onStart() {
        // Without this flag the platform turns every accessibility service off, and TalkBack could not run.
        automation = getUiAutomation(UiAutomation.FLAG_DONT_SUPPRESS_ACCESSIBILITY_SERVICES);
        AccessibilityServiceInfo info = automation.getServiceInfo();
        info.flags |= AccessibilityServiceInfo.FLAG_RETRIEVE_INTERACTIVE_WINDOWS
                | AccessibilityServiceInfo.FLAG_REPORT_VIEW_IDS;
        automation.setServiceInfo(info);
        automation.setOnAccessibilityEventListener(this::record);
        try (LocalServerSocket server = new LocalServerSocket("kumiko-driver")) {
            Bundle ready = new Bundle();
            ready.putString("stream", "driver ready\n");
            sendStatus(0, ready);
            boolean running = true;
            while (running) running = serve(server.accept());
        } catch (Exception e) {
            Bundle failure = new Bundle();
            failure.putString("stream", "driver failed: " + e + "\n");
            finish(Activity.RESULT_CANCELED, failure);
            return;
        }
        finish(Activity.RESULT_OK, new Bundle());
    }

    private boolean serve(LocalSocket socket) {
        try (LocalSocket client = socket;
                BufferedReader in = new BufferedReader(new InputStreamReader(client.getInputStream(), StandardCharsets.UTF_8));
                OutputStream out = client.getOutputStream()) {
            for (String line = in.readLine(); line != null; line = in.readLine()) {
                JSONObject request = new JSONObject(line);
                boolean quit = request.getString("command").equals("quit");
                JSONObject answer;
                try {
                    answer = quit ? new JSONObject() : run(request);
                } catch (Exception e) {
                    answer = new JSONObject().put("error", e.toString());
                }
                out.write((answer + "\n").getBytes(StandardCharsets.UTF_8));
                out.flush();
                if (quit) return false;
            }
        } catch (Exception e) {
            android.util.Log.w("KumikoDriver", e); // the next connection gets a fresh start
        }
        return true;
    }

    private JSONObject run(JSONObject request) throws Exception {
        JSONObject answer = new JSONObject();
        switch (request.getString("command")) {
            case "ping": return answer.put("ok", true);
            case "gesture": gesture(request.getJSONArray("fingers")); return answer;
            case "mouse": mouse(request); return answer;
            case "key": key(request.getInt("code"), request.optInt("meta")); return answer;
            case "tree": return answer.put("nodes", tree(request.getString("package")));
            case "act": return answer.put("done", act(request));
            case "explore": exploreByTouch(request.getBoolean("on")); return answer;
            case "events": return answer.put("events", takeEvents(request.optBoolean("clear")));
            case "speech": return answer.put("spoken", takeSpeech(request.optBoolean("clear")));
            case "ime": return ime(request);
            case "clipboard": return clipboard(request);
            default: throw new IllegalArgumentException("unknown command");
        }
    }

    // ── Input ──

    /** Each finger is a list of points [ms, x, y]: down at the first, up at the last, straight lines between them. */
    private void gesture(JSONArray fingers) throws Exception {
        int count = fingers.length();
        long end = 0;
        for (int i = 0; i < count; i++) {
            JSONArray path = fingers.getJSONArray(i);
            end = Math.max(end, path.getJSONArray(path.length() - 1).getLong(0));
        }
        long start = SystemClock.uptimeMillis();
        List<Integer> down = new ArrayList<>();
        for (long t = 0; ; t = Math.min(t + STEP_MS, end)) {
            boolean moved = !down.isEmpty();
            for (int i = 0; i < count; i++) {
                JSONArray path = fingers.getJSONArray(i);
                long from = path.getJSONArray(0).getLong(0);
                long to = path.getJSONArray(path.length() - 1).getLong(0);
                if (t >= from && !down.contains(i) && t < to) {
                    down.add(i);
                    send(fingers, down, down.size() - 1, down.size() == 1 ? MotionEvent.ACTION_DOWN : MotionEvent.ACTION_POINTER_DOWN, start, t);
                    moved = false;
                } else if (t >= to && down.contains(i)) {
                    if (moved) send(fingers, down, 0, MotionEvent.ACTION_MOVE, start, t);
                    moved = false;
                    int index = down.indexOf(i);
                    send(fingers, down, index, down.size() == 1 ? MotionEvent.ACTION_UP : MotionEvent.ACTION_POINTER_UP, start, t);
                    down.remove(index);
                }
            }
            if (moved && !down.isEmpty()) send(fingers, down, 0, MotionEvent.ACTION_MOVE, start, t);
            if (t >= end) break;
        }
    }

    private void send(JSONArray fingers, List<Integer> down, int index, int action, long start, long t) throws Exception {
        MotionEvent.PointerProperties[] properties = new MotionEvent.PointerProperties[down.size()];
        MotionEvent.PointerCoords[] coords = new MotionEvent.PointerCoords[down.size()];
        for (int i = 0; i < down.size(); i++) {
            properties[i] = new MotionEvent.PointerProperties();
            properties[i].id = down.get(i);
            properties[i].toolType = MotionEvent.TOOL_TYPE_FINGER;
            coords[i] = at(fingers.getJSONArray(down.get(i)), t);
        }
        if (action == MotionEvent.ACTION_POINTER_DOWN || action == MotionEvent.ACTION_POINTER_UP)
            action |= index << MotionEvent.ACTION_POINTER_INDEX_SHIFT;
        long wait = start + t - SystemClock.uptimeMillis();
        if (wait > 0) SystemClock.sleep(wait);
        inject(MotionEvent.obtain(start, Math.max(start + t, SystemClock.uptimeMillis()), action, down.size(), properties, coords,
                0, 0, 1, 1, 0, 0, InputDevice.SOURCE_TOUCHSCREEN, 0));
    }

    private static MotionEvent.PointerCoords at(JSONArray path, long t) throws Exception {
        MotionEvent.PointerCoords coords = new MotionEvent.PointerCoords();
        coords.pressure = 1;
        coords.size = 1;
        JSONArray before = path.getJSONArray(0), after = before;
        for (int i = 0; i < path.length(); i++) {
            after = path.getJSONArray(i);
            if (after.getLong(0) >= t) break;
            before = after;
        }
        long span = after.getLong(0) - before.getLong(0);
        double part = span <= 0 ? 1 : Math.min(1, Math.max(0, (t - before.getLong(0)) / (double) span));
        coords.x = (float) (before.getDouble(1) + (after.getDouble(1) - before.getDouble(1)) * part);
        coords.y = (float) (before.getDouble(2) + (after.getDouble(2) - before.getDouble(2)) * part);
        return coords;
    }

    /** A mouse: "move" (hover), "exit", "click" and "wheel" (notches), at x and y, with the key modifiers in "meta". */
    private void mouse(JSONObject request) throws Exception {
        float x = (float) request.getDouble("x"), y = (float) request.getDouble("y");
        int meta = request.optInt("meta");
        long now = SystemClock.uptimeMillis();
        switch (request.getString("kind")) {
            case "move": inject(mouseEvent(now, MotionEvent.ACTION_HOVER_MOVE, x, y, 0, meta, 0)); break;
            case "exit": inject(mouseEvent(now, MotionEvent.ACTION_HOVER_EXIT, x, y, 0, meta, 0)); break;
            case "wheel": inject(mouseEvent(now, MotionEvent.ACTION_SCROLL, x, y, 0, meta, (float) request.getDouble("notches"))); break;
            case "click":
                inject(mouseEvent(now, MotionEvent.ACTION_DOWN, x, y, MotionEvent.BUTTON_PRIMARY, meta, 0));
                inject(mouseEvent(now, MotionEvent.ACTION_UP, x, y, 0, meta, 0));
                break;
            default: throw new IllegalArgumentException("unknown kind");
        }
    }

    private static MotionEvent mouseEvent(long downTime, int action, float x, float y, int buttons, int meta, float wheel) {
        MotionEvent.PointerProperties properties = new MotionEvent.PointerProperties();
        properties.id = 0;
        properties.toolType = MotionEvent.TOOL_TYPE_MOUSE;
        MotionEvent.PointerCoords coords = new MotionEvent.PointerCoords();
        coords.x = x;
        coords.y = y;
        coords.setAxisValue(MotionEvent.AXIS_VSCROLL, wheel);
        return MotionEvent.obtain(downTime, SystemClock.uptimeMillis(), action, 1, new MotionEvent.PointerProperties[] {properties},
                new MotionEvent.PointerCoords[] {coords}, meta, buttons, 1, 1, 0, 0, InputDevice.SOURCE_MOUSE, 0);
    }

    private void key(int code, int meta) {
        long now = SystemClock.uptimeMillis();
        for (int action : new int[] {KeyEvent.ACTION_DOWN, KeyEvent.ACTION_UP})
            inject(new KeyEvent(now, SystemClock.uptimeMillis(), action, code, 0, meta, KeyCharacterMap.VIRTUAL_KEYBOARD, 0, 0, InputDevice.SOURCE_KEYBOARD));
    }

    private void inject(InputEvent event) {
        if (!automation.injectInputEvent(event, true)) throw new IllegalStateException("the system refused an input event: " + event);
    }

    // ── The accessibility tree ──

    private JSONArray tree(String packageName) throws Exception {
        automation.clearCache();
        nodes.clear();
        JSONArray result = new JSONArray();
        for (AccessibilityWindowInfo window : automation.getWindows()) {
            AccessibilityNodeInfo root = window.getRoot();
            if (root != null && packageName.contentEquals(root.getPackageName())) collect(root, -1, 0, result);
        }
        return result;
    }

    private void collect(AccessibilityNodeInfo node, int parent, int depth, JSONArray result) throws Exception {
        if (node == null || depth > 60) return;
        Integer number = numbers.get(node);
        if (number == null) numbers.put(node, number = numbers.size() + 1);
        nodes.put(number, node);
        result.put(describe(node, number, parent, depth));
        for (int i = 0; i < node.getChildCount(); i++) collect(node.getChild(i), number, depth + 1, result);
    }

    private static JSONObject describe(AccessibilityNodeInfo node, int number, int parent, int depth) throws Exception {
        Rect bounds = new Rect();
        node.getBoundsInScreen(bounds);
        JSONArray actions = new JSONArray();
        for (AccessibilityNodeInfo.AccessibilityAction action : node.getActionList())
            actions.put(new JSONObject().put("id", action.getId()).put("label", text(action.getLabel())));
        JSONObject result = new JSONObject()
                .put("id", number).put("parent", parent).put("depth", depth)
                .put("class", text(node.getClassName())).put("text", text(node.getText()))
                .put("description", text(node.getContentDescription())).put("state", text(node.getStateDescription()))
                .put("hint", text(node.getHintText())).put("tooltip", text(node.getTooltipText()))
                .put("role", text(node.getExtras().getCharSequence("AccessibilityNodeInfo.roleDescription")))
                .put("bounds", new JSONArray(new int[] {bounds.left, bounds.top, bounds.right, bounds.bottom}))
                .put("actions", actions)
                .put("checkable", node.isCheckable()).put("checked", node.isChecked()).put("selected", node.isSelected())
                .put("enabled", node.isEnabled()).put("focusable", node.isFocusable()).put("focused", node.isFocused())
                .put("heading", node.isHeading()).put("clickable", node.isClickable()).put("editable", node.isEditable())
                .put("scrollable", node.isScrollable()).put("visible", node.isVisibleToUser())
                .put("important", node.isImportantForAccessibility()).put("readerFocus", node.isAccessibilityFocused());
        AccessibilityNodeInfo.CollectionInfo collection = node.getCollectionInfo();
        if (collection != null) result.put("collection", new JSONArray(new int[] {collection.getRowCount(), collection.getColumnCount()}));
        AccessibilityNodeInfo.CollectionItemInfo item = node.getCollectionItemInfo();
        if (item != null) result.put("item", new JSONArray(new int[] {item.getRowIndex(), item.getColumnIndex()}));
        return result;
    }

    private static Object text(CharSequence value) {
        return value == null ? JSONObject.NULL : value.toString();
    }

    private boolean act(JSONObject request) throws Exception {
        AccessibilityNodeInfo node = nodes.get(request.getInt("id"));
        if (node == null) throw new IllegalArgumentException("no such node in the last tree");
        Bundle arguments = new Bundle();
        if (request.has("text"))
            arguments.putCharSequence(AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE, request.getString("text"));
        return node.performAction(request.getInt("action"), arguments);
    }

    /** The system takes a screen reader's focus only while some service explores by touch. */
    private void exploreByTouch(boolean on) {
        AccessibilityServiceInfo info = automation.getServiceInfo();
        int flag = AccessibilityServiceInfo.FLAG_REQUEST_TOUCH_EXPLORATION_MODE;
        info.flags = on ? info.flags | flag : info.flags & ~flag;
        automation.setServiceInfo(info);
    }

    private void record(AccessibilityEvent event) {
        try {
            JSONObject entry = new JSONObject()
                    .put("type", AccessibilityEvent.eventTypeToString(event.getEventType()))
                    .put("package", text(event.getPackageName())).put("class", text(event.getClassName()))
                    .put("text", text(event.getText().isEmpty() ? null : String.join(" ", strings(event.getText()))))
                    .put("description", text(event.getContentDescription()))
                    .put("changes", event.getContentChangeTypes());
            synchronized (events) {
                events.add(entry);
            }
        } catch (Exception e) {
            android.util.Log.w("KumikoDriver", e);
        }
    }

    private static List<String> strings(List<CharSequence> values) {
        List<String> result = new ArrayList<>();
        for (CharSequence value : values) if (value != null) result.add(value.toString());
        return result;
    }

    private JSONArray takeEvents(boolean clear) {
        synchronized (events) {
            JSONArray result = new JSONArray(events);
            if (clear) events.clear();
            return result;
        }
    }

    private static JSONArray takeSpeech(boolean clear) {
        synchronized (TestSpeech.SPOKEN) {
            JSONArray result = new JSONArray(TestSpeech.SPOKEN);
            if (clear) TestSpeech.SPOKEN.clear();
            return result;
        }
    }

    // ── The input method and the clipboard ──

    private static <T> T onMain(java.util.concurrent.Callable<T> work) throws Exception {
        FutureTask<T> task = new FutureTask<>(work);
        new Handler(Looper.getMainLooper()).post(task);
        return task.get(10, TimeUnit.SECONDS);
    }

    private static JSONObject ime(JSONObject request) throws Exception {
        TestIme ime = TestIme.current;
        JSONObject answer = new JSONObject().put("running", ime != null)
                .put("editing", ime != null && TestIme.editor != null && TestIme.editor.inputType != 0);
        String action = request.optString("action");
        if (action.isEmpty()) return answer;
        if (ime == null) throw new IllegalStateException("the test input method is not running");
        return onMain(() -> {
            InputConnection connection = ime.getCurrentInputConnection();
            if (connection == null) throw new IllegalStateException("no input connection");
            String text = request.optString("text");
            switch (action) {
                case "compose": answer.put("done", connection.setComposingText(text, 1)); break;
                case "commit": answer.put("done", connection.commitText(text, 1)); break;
                case "finish": answer.put("done", connection.finishComposingText()); break;
                case "delete": answer.put("done", connection.deleteSurroundingText(request.getInt("count"), 0)); break;
                case "read":
                    answer.put("before", text(connection.getTextBeforeCursor(100, 0)));
                    answer.put("after", text(connection.getTextAfterCursor(100, 0)));
                    break;
                default: throw new IllegalArgumentException("unknown action");
            }
            return answer;
        });
    }

    /** Only the app in front and the package of the current input method may read the clipboard, so that must be this one. */
    private JSONObject clipboard(JSONObject request) throws Exception {
        return onMain(() -> {
            ClipboardManager clipboard = (ClipboardManager) getContext().getSystemService(Context.CLIPBOARD_SERVICE);
            if (request.has("set")) clipboard.setPrimaryClip(ClipData.newPlainText("test", request.getString("set")));
            ClipData clip = clipboard.getPrimaryClip();
            return new JSONObject().put("text", clip == null || clip.getItemCount() == 0 ? JSONObject.NULL : text(clip.getItemAt(0).getText()));
        });
    }
}
