ScriptName BSC_Castle Hidden
{Purchase of the castle itself. It belongs to SkystoneCastle.esp: a sign at the gate takes the gold, hands over the key and the deed,
then disappears. Nothing of that plugin is changed: what is done here is what the sign does, or its opposite.}

; The sign is not persistent: it is only found while the player is around the gate. None otherwise.
ObjectReference Function FindSign() Global
	Return Game.GetFormFromFile(0x7992C1, "SkystoneCastle.esp") as ObjectReference
EndFunction

; LA_SS_SkystoneKey
Form Function GetHouseKey() Global
	Return Game.GetFormFromFile(0x7992BC, "SkystoneCastle.esp")
EndFunction

; LA_SS_HouseDeed
Form Function GetDeed() Global
	Return Game.GetFormFromFile(0x7992BB, "SkystoneCastle.esp")
EndFunction

; Away from the gate, the key or the deed tells.
Bool Function IsOwned() Global
	ObjectReference Sign = FindSign()
	If Sign
		Return Sign.IsDisabled()
	EndIf
	Actor Player = Game.GetPlayer()
	Return Player.GetItemCount(GetHouseKey()) > 0 || Player.GetItemCount(GetDeed()) > 0
EndFunction

; Called from a menu: nothing here may wait for the game to be unpaused.
Function SetOwned(ObjectReference akSign, Bool abOwned) Global
	Hold(GetHouseKey(), abOwned)
	Hold(GetDeed(), abOwned)
	If abOwned
		akSign.DisableNoWait()
	Else
		akSign.EnableNoWait()
	EndIf
EndFunction

; The player carries one, or none.
Function Hold(Form akItem, Bool abHeld) Global
	Actor Player = Game.GetPlayer()
	Int Count = Player.GetItemCount(akItem)
	If abHeld && Count == 0
		Player.AddItem(akItem, 1, True)
	ElseIf !abHeld && Count > 0
		Player.RemoveItem(akItem, Count, True)
	EndIf
EndFunction
