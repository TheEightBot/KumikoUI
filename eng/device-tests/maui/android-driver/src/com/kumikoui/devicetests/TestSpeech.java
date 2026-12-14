package com.kumikoui.devicetests;

import android.media.AudioFormat;
import android.speech.tts.SynthesisCallback;
import android.speech.tts.SynthesisRequest;
import android.speech.tts.TextToSpeech;
import android.speech.tts.TextToSpeechService;
import java.util.ArrayList;
import java.util.List;

/** A text-to-speech engine that keeps the text and plays a moment of silence. */
public final class TestSpeech extends TextToSpeechService {
    static final List<String> SPOKEN = new ArrayList<>();

    @Override
    protected int onIsLanguageAvailable(String language, String country, String variant) {
        return TextToSpeech.LANG_COUNTRY_AVAILABLE;
    }

    @Override
    protected String[] onGetLanguage() {
        return new String[] {"eng", "USA", ""};
    }

    @Override
    protected int onLoadLanguage(String language, String country, String variant) {
        return TextToSpeech.LANG_COUNTRY_AVAILABLE;
    }

    @Override
    protected void onStop() {}

    @Override
    protected void onSynthesizeText(SynthesisRequest request, SynthesisCallback callback) {
        CharSequence text = request.getCharSequenceText();
        synchronized (SPOKEN) {
            SPOKEN.add(text == null ? "" : text.toString());
        }
        callback.start(16000, AudioFormat.ENCODING_PCM_16BIT, 1);
        byte[] silence = new byte[320];
        callback.audioAvailable(silence, 0, silence.length);
        callback.done();
    }
}
