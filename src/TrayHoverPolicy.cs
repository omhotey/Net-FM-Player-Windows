namespace NetFm {
  static class TrayHoverPolicy {
    public static bool ShouldHide(bool inPanel, bool pressed, double idleSeconds) {
      return (!inPanel && pressed) || idleSeconds >= 3;
    }
  }
}
