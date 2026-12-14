package com.kumikoui.devicetests;

import android.inputmethodservice.InputMethodService;
import android.view.View;
import android.view.inputmethod.EditorInfo;

/** An input method without keys: the driver composes and commits text through its connection to the app. */
public final class TestIme extends InputMethodService {
    static volatile TestIme current;
    static volatile EditorInfo editor;

    @Override
    public void onCreate() {
        super.onCreate();
        current = this;
    }

    @Override
    public void onDestroy() {
        current = null;
        super.onDestroy();
    }

    @Override
    public View onCreateInputView() {
        View view = new View(this);
        view.setMinimumHeight(8);
        return view;
    }

    @Override
    public void onStartInput(EditorInfo info, boolean restarting) {
        super.onStartInput(info, restarting);
        editor = info;
    }

    @Override
    public void onFinishInput() {
        super.onFinishInput();
        editor = null;
    }
}
