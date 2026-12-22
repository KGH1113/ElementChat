using System.Text;
using ElementChat.Chat;
using ElementChat.Overlay.Feed;
using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Look;

// Each mounted row owns one result. A message can move into the two faded
// positions without changing its words. Formatting the same line again would
// allocate a string on every such move. Only text inputs participate in the key.
internal sealed class ChatRunText
{
  private ChatLine _line;
  private bool _names,
    _colon,
    _badges;
  private Color _name,
    _amount;
  private string _text;

  [ElementUI.Pure]
  public string Read(ChatRow row, bool names, bool colon, bool badges, Color name, Color amount)
  {
    if (
      _text == null
      || !ReferenceEquals(_line, row.Line)
      || _names != names
      || _colon != colon
      || _badges != badges
      || !_name.Equals(name)
      || !_amount.Equals(amount)
    )
    {
      _line = row.Line;
      _names = names;
      _colon = colon;
      _badges = badges;
      _name = name;
      _amount = amount;
      _text = ChatWords.Run(row, names, colon, badges, name, amount);
    }
    return _text;
  }
}
