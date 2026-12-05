package com.week.vi.push;

import android.app.Activity;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.os.Build;

import com.google.firebase.FirebaseApp;
import com.google.firebase.FirebaseOptions;
import com.google.firebase.messaging.FirebaseMessaging;
import com.unity3d.player.UnityPlayer;

/**
 * Push notifications (Firebase Cloud Messaging) for WeeK VI.
 * Firebase is started from code with the project's public client settings (no google-services.json / gradle plugin),
 * then the device token is handed back to Unity, which registers it for the player through Cloud Code.
 * While the game is closed or in the background, Android shows the "notification" part of a message by itself.
 */
public class WeekPush {
    public static final String CHANNEL = "week_messages";

    public static void init(final Activity activity, String apiKey, String appId, String projectId, String senderId,
                            final String unityObject, final String unityMethod) {
        try {
            if (FirebaseApp.getApps(activity.getApplicationContext()).isEmpty()) {
                FirebaseOptions options = new FirebaseOptions.Builder()
                        .setApiKey(apiKey)
                        .setApplicationId(appId)
                        .setProjectId(projectId)
                        .setGcmSenderId(senderId)
                        .build();
                FirebaseApp.initializeApp(activity.getApplicationContext(), options);
            }
            createChannel(activity);
            FirebaseMessaging.getInstance().getToken().addOnCompleteListener(task -> {
                String token = task.isSuccessful() && task.getResult() != null ? task.getResult() : "";
                UnityPlayer.UnitySendMessage(unityObject, unityMethod, token);
            });
        } catch (Throwable t) {
            UnityPlayer.UnitySendMessage(unityObject, unityMethod, "");
        }
    }

    static void createChannel(Activity activity) {
        if (Build.VERSION.SDK_INT < 26) return;
        NotificationManager nm = (NotificationManager) activity.getSystemService(Activity.NOTIFICATION_SERVICE);
        if (nm == null || nm.getNotificationChannel(CHANNEL) != null) return;
        NotificationChannel ch = new NotificationChannel(CHANNEL, "Mesajlar", NotificationManager.IMPORTANCE_HIGH);
        ch.setDescription("Özel mesajlar ve online oyun davetleri");
        nm.createNotificationChannel(ch);
    }
}
