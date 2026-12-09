package com.week.vi.browser;

import android.app.Activity;
import android.app.Dialog;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.Typeface;
import android.net.Uri;
import android.os.Build;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowManager;
import android.webkit.CookieManager;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.TextView;

import com.unity3d.player.UnityPlayer;

/**
 * WeeK Browser: a full-screen in-game web view for external links.
 * Safety: https only (http is upgraded, every other scheme is blocked), no file/content access, no JavaScript bridge,
 * no third-party cookies, Safe Browsing on, mixed content blocked. weekvi:// links go back to the game;
 * APK downloads are handed to the system after the game asks (Unity side), nothing is installed silently.
 */
public class WeekBrowser {
    static Dialog dialog;
    static WebView web;
    static TextView urlText, lockText;

    static int dp(Activity a, int v) { return (int) (v * a.getResources().getDisplayMetrics().density + 0.5f); }

    public static void open(final String url, final String unityObject) {
        final Activity a = UnityPlayer.currentActivity;
        if (a == null) return;
        a.runOnUiThread(new Runnable() {
            public void run() {
                try { show(a, url, unityObject); } catch (Throwable t) { UnityPlayer.UnitySendMessage(unityObject, "OnBrowserError", String.valueOf(t)); }
            }
        });
    }

    public static void close() {
        final Activity a = UnityPlayer.currentActivity;
        if (a == null) return;
        a.runOnUiThread(new Runnable() { public void run() { dismiss(); } });
    }

    static void dismiss() {
        if (web != null) { web.stopLoading(); web.destroy(); web = null; }
        if (dialog != null) { dialog.dismiss(); dialog = null; }
    }

    static void show(final Activity a, String url, final String unityObject) {
        dismiss();
        dialog = new Dialog(a, android.R.style.Theme_Black_NoTitleBar_Fullscreen);
        dialog.requestWindowFeature(Window.FEATURE_NO_TITLE);

        LinearLayout root = new LinearLayout(a);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(Color.rgb(8, 11, 18));

        LinearLayout bar = new LinearLayout(a);
        bar.setOrientation(LinearLayout.HORIZONTAL);
        bar.setGravity(Gravity.CENTER_VERTICAL);
        bar.setPadding(dp(a, 12), dp(a, 6), dp(a, 6), dp(a, 6));
        bar.setBackgroundColor(Color.rgb(12, 17, 28));

        TextView brand = new TextView(a);
        brand.setText("WeeK Browser");
        brand.setTextColor(Color.rgb(0, 229, 255));
        brand.setTypeface(Typeface.DEFAULT_BOLD);
        brand.setTextSize(15);
        bar.addView(brand);

        lockText = new TextView(a);
        lockText.setText("  🔒 ");
        lockText.setTextColor(Color.rgb(80, 220, 120));
        lockText.setTextSize(14);
        bar.addView(lockText);

        urlText = new TextView(a);
        urlText.setTextColor(Color.rgb(200, 210, 225));
        urlText.setTextSize(13);
        urlText.setSingleLine(true);
        urlText.setEllipsize(android.text.TextUtils.TruncateAt.MIDDLE);
        bar.addView(urlText, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f));

        TextView back = button(a, "←");
        back.setOnClickListener(new View.OnClickListener() { public void onClick(View v) { if (web != null && web.canGoBack()) web.goBack(); } });
        bar.addView(back);
        TextView x = button(a, "✕  KAPAT");
        x.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) { dismiss(); UnityPlayer.UnitySendMessage(unityObject, "OnBrowserClosed", ""); }
        });
        bar.addView(x);
        root.addView(bar, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(a, 48)));

        final ProgressBar progress = new ProgressBar(a, null, android.R.attr.progressBarStyleHorizontal);
        progress.setMax(100);
        root.addView(progress, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(a, 3)));

        web = new WebView(a);
        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);          // normal sites need it; there is NO addJavascriptInterface bridge
        s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
        s.setAllowFileAccessFromFileURLs(false);
        s.setAllowUniversalAccessFromFileURLs(false);
        s.setGeolocationEnabled(false);
        s.setSaveFormData(false);
        s.setSupportMultipleWindows(false);
        s.setJavaScriptCanOpenWindowsAutomatically(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        if (Build.VERSION.SDK_INT >= 26) s.setSafeBrowsingEnabled(true);
        s.setUserAgentString(s.getUserAgentString() + " WeeKBrowser/1.0");
        CookieManager.getInstance().setAcceptThirdPartyCookies(web, false);

        web.setWebChromeClient(new WebChromeClient() {
            public void onProgressChanged(WebView view, int p) { progress.setProgress(p); progress.setVisibility(p >= 100 ? View.INVISIBLE : View.VISIBLE); }
        });
        web.setWebViewClient(new WebViewClient() {
            public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest req) { return route(view, req.getUrl().toString(), unityObject); }
            @SuppressWarnings("deprecation")
            public boolean shouldOverrideUrlLoading(WebView view, String u) { return route(view, u, unityObject); }
            public void onPageStarted(WebView view, String u, android.graphics.Bitmap icon) { showUrl(u); }
        });
        web.setDownloadListener(new android.webkit.DownloadListener() {
            public void onDownloadStart(String u, String ua, String cd, String mime, long len) {
                UnityPlayer.UnitySendMessage(unityObject, "OnBrowserDownload", u);
            }
        });
        root.addView(web, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, 0, 1f));

        dialog.setContentView(root);
        dialog.setOnCancelListener(new android.content.DialogInterface.OnCancelListener() {
            public void onCancel(android.content.DialogInterface d) { dismiss(); UnityPlayer.UnitySendMessage(unityObject, "OnBrowserClosed", ""); }
        });
        dialog.setOnKeyListener(new android.content.DialogInterface.OnKeyListener() {
            public boolean onKey(android.content.DialogInterface d, int code, android.view.KeyEvent e) {
                if (code == android.view.KeyEvent.KEYCODE_BACK && e.getAction() == android.view.KeyEvent.ACTION_UP && web != null && web.canGoBack()) { web.goBack(); return true; }
                return false;
            }
        });
        Window w = dialog.getWindow();
        if (w != null) w.setLayout(WindowManager.LayoutParams.MATCH_PARENT, WindowManager.LayoutParams.MATCH_PARENT);
        dialog.show();
        showUrl(url);
        web.loadUrl(url);
    }

    static TextView button(Activity a, String t) {
        TextView b = new TextView(a);
        b.setText(t);
        b.setTextColor(Color.WHITE);
        b.setTextSize(14);
        b.setTypeface(Typeface.DEFAULT_BOLD);
        b.setPadding(dp(a, 14), dp(a, 8), dp(a, 14), dp(a, 8));
        return b;
    }

    static void showUrl(String u) {
        if (urlText == null) return;
        Uri p = Uri.parse(u);
        boolean https = "https".equalsIgnoreCase(p.getScheme());
        urlText.setText(p.getHost() != null ? p.getHost() + (p.getPath() != null ? p.getPath() : "") : u);
        lockText.setText(https ? "  🔒 " : "  ⚠ ");
        lockText.setTextColor(https ? Color.rgb(80, 220, 120) : Color.rgb(255, 180, 60));
    }

    /** true = handled here (blocked or sent elsewhere), false = let the web view load it. */
    static boolean route(WebView view, String u, String unityObject) {
        Uri p = Uri.parse(u);
        String scheme = p.getScheme() == null ? "" : p.getScheme().toLowerCase();
        if (scheme.equals("https")) return false;
        if (scheme.equals("http")) { view.loadUrl("https://" + u.substring(7)); return true; }   // upgrade, never plain http
        if (scheme.equals("weekvi")) { dismiss(); UnityPlayer.UnitySendMessage(unityObject, "OnBrowserGameLink", u); return true; }
        UnityPlayer.UnitySendMessage(unityObject, "OnBrowserBlocked", u);   // intent:, market:, file:, javascript:, data: ...
        return true;
    }
}
