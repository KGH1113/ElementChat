using ElementChat.Overlay.Settings;
using ElementKit;
using ElementUI;
using static ElementKit.EditorParts;
using static ElementUI.UI;

namespace ElementChat.Editing.Inspector;

// Who wrote a message: where the name stands, what marks it, and its color, a viewer's first and each role's
// under the switch that colors names by role. A role's color is its badge's too.
internal static class NamesTab
{
  public static View Body(EditorViewModel<ChatSettings> vm) =>
    VStack(
      spacing: 10,
      Toggle(vm.L("이름 보이기", "Show names"), Bind(() => vm.Settings.ShowNames)),
      Picker(
          vm.L("이름 자리", "Name placement"),
          new[] { vm.L("이어서", "Inline"), vm.L("나란히", "Beside") },
          Bind(() => vm.Settings.Flow)
        )
        .Disabled(() => !vm.Settings.ShowNames),
      Toggle(vm.L("이름 뒤에 콜론", "Colon after names"), Bind(() => vm.Settings.Colon))
        .Disabled(() => !vm.Settings.ShowNames),
      Toggle(vm.L("역할 배지", "Role badges"), Bind(() => vm.Settings.Badges)).Disabled(() => !vm.Settings.ShowNames),
      ColorPicker(vm.L("이름 색", "Name color"), Bind(() => vm.Settings.NameColor), gradient: false)
        .Disabled(() => !vm.Settings.ShowNames),
      Toggle(vm.L("역할마다 다른 이름 색", "Color names by role"), Bind(() => vm.Settings.RoleColors))
        .Disabled(() => !vm.Settings.ShowNames),
      ColorPicker(vm.L("멤버", "Member"), Bind(() => vm.Settings.MemberColor), gradient: false)
        .Disabled(() => !vm.Settings.ShowNames || (!vm.Settings.RoleColors && !vm.Settings.Badges)),
      ColorPicker(vm.L("관리자", "Moderator"), Bind(() => vm.Settings.ModeratorColor), gradient: false)
        .Disabled(() => !vm.Settings.ShowNames || (!vm.Settings.RoleColors && !vm.Settings.Badges)),
      ColorPicker(vm.L("채널 주인", "Channel owner"), Bind(() => vm.Settings.OwnerColor), gradient: false)
        .Disabled(() => !vm.Settings.ShowNames || (!vm.Settings.RoleColors && !vm.Settings.Badges))
    );
}
