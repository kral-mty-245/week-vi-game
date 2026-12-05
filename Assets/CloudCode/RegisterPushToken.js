// WeeK VI - Cloud Code script: remembers this player's phone (Firebase Cloud Messaging token) for push notifications.
// Called by the game (PushService.cs) after sign-in. Tokens live in a private Cloud Save entity that players cannot read.
const { DataApi } = require("@unity-services/cloud-save-1.4");

module.exports = async ({ params, context, logger }) => {
  const token = String(params.token || "").trim();
  if (token.length < 20 || token.length > 4096) return { ok: false, reason: "bad token" };
  const api = new DataApi(context);
  try {
    await api.setPrivateCustomItem(context.projectId, "pushtokens", { key: context.playerId, value: token });
    return { ok: true };
  } catch (err) {
    logger.error("RegisterPushToken failed", { "error.message": err.message });
    return { ok: false, reason: "save failed" };
  }
};

module.exports.params = {
  token: { type: "String", required: true },
};
