using Element.Updates;

namespace ElementChat.Updates;

// One line under the switch: what happened to updates, and what to do about it. The words are Element's own
// (its Locales/*/updates.json).
internal static class UpdateStatusText
{
  public static string For(UpdateReport report, bool automatic, bool korean)
  {
    string L(string ko, string en) => korean ? ko : en;
    if (report == null)
      return L("이 설치에서는 자동 업데이트를 쓸 수 없어요.", "This install can't update itself.");
    if (!automatic)
      return L(
        "자동 업데이트가 꺼져 있어요. 새 버전은 GitHub Releases에서 받아 설치해 주세요.",
        "Automatic updates are off. Get new versions from GitHub Releases."
      );
    string running = report.Version;
    string target = report.Target;
    return report.Outcome switch
    {
      UpdateOutcomes.Updated => L(
        $"이번에 게임을 켜면서 {running} 버전으로 업데이트했어요.",
        $"Updated to {running} when the game started."
      ),
      UpdateOutcomes.UpToDate => L(
        $"{running} 버전이 최신이에요. 게임을 켤 때마다 확인해요.",
        $"{running} is the latest version. {ModIdentity.Id} checks every time the game starts."
      ),
      UpdateOutcomes.Downloading => L(
        $"{target} 버전을 받고 있어요. 다음에 게임을 켜면 적용돼요.",
        $"Downloading {target}. You'll get it the next time the game starts."
      ),
      UpdateOutcomes.Ready => L(
        $"{target} 버전을 받았어요. 얼불춤을 다시 켜면 적용돼요.",
        $"{target} is downloaded. Restart ADOFAI to use it."
      ),
      UpdateOutcomes.Skipped => L(
        $"{target} 버전이 켜지지 않아 {running} 버전을 계속 써요. 다음 버전부터는 다시 자동으로 업데이트해요.",
        $"{target} didn't start, so you're still on {running}. Automatic updates resume with the next release."
      ),
      UpdateOutcomes.NeedsElement => L(
        $"Element를 업데이트하면 {target} 버전으로 업데이트해요.",
        $"Update Element to get {target}."
      ),
      UpdateOutcomes.Off => L(
        "다음에 게임을 켤 때부터 새 버전을 확인해요.",
        $"{ModIdentity.Id} will check for new versions from the next game start."
      ),
      UpdateOutcomes.Development => L(
        "개발 빌드는 자동으로 업데이트하지 않아요.",
        "Development builds don't update themselves."
      ),
      UpdateOutcomes.Error => Failure(report.Error, korean),
      _ => L("다음에 게임을 켜면 새 버전을 확인해요.", "Checks for a new version the next time the game starts."),
    };
  }

  private static string Failure(string error, bool korean)
  {
    string L(string ko, string en) => korean ? ko : en;
    return error switch
    {
      UpdateErrors.Network => L(
        "업데이트를 받지 못했어요. 인터넷 연결을 확인하고 얼불춤을 다시 켜 주세요.",
        "Couldn't get the update. Check your internet connection and restart ADOFAI."
      ),
      UpdateErrors.Damaged => L(
        "받은 업데이트 파일이 손상돼 설치하지 않았어요. 얼불춤을 다시 켜면 새로 받아요.",
        "The update was damaged, so it wasn't installed. Restart ADOFAI to download it again."
      ),
      UpdateErrors.Disk => L(
        "업데이트를 저장하지 못했어요. 디스크 공간과 모드 폴더 권한을 확인해 주세요.",
        "Couldn't save the update. Check free disk space and the mod folder's permissions."
      ),
      _ => L(
        "업데이트하지 못했어요. UMM 로그의 [Update] 줄에서 이유를 볼 수 있어요.",
        "Couldn't update. The [Update] lines in the UMM log say why."
      ),
    };
  }
}
