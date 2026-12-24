ScriptName BSC_Castle Hidden
{Purchase of the castle itself. It belongs to SkystoneCastle.esp: a sign at the gate takes the gold, hands over the key and the deed,
then disappears. Nothing of that plugin is changed: what is done here is what the sign does, or its opposite. Its price is a number that its author left open to
other plugins, as its question is: both are given in the game, to the sign itself, and only once the player has left the prices as made.}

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

; What the sign asks for when nobody has touched it.
Int Function BasePrice() Global
	Return 60000
EndFunction

; LA_SS_ForSaleMessage, the question of the sign. Its price is written in full.
Message Function OwnQuestion() Global
	Return Game.GetFormFromFile(0x7992BD, "SkystoneCastle.esp") as Message
EndFunction

; BSC_CastlePrice1 to BSC_CastlePrice3, by level: the sign gives no number to its question, so that each level has its own, with the price in its text.
Message Function QuestionAt(Int aiLevel) Global
	If aiLevel == 1
		Return Game.GetFormFromFile(0x0F0361, BSC_Hall.PluginName()) as Message
	ElseIf aiLevel == 2
		Return Game.GetFormFromFile(0x0F0362, BSC_Hall.PluginName()) as Message
	ElseIf aiLevel == 3
		Return Game.GetFormFromFile(0x0F0363, BSC_Hall.PluginName()) as Message
	EndIf
	Return OwnQuestion()
EndFunction

; Has the sign ask for the price of the level, and take it. A sign that asks anything but its own question or one of ours, or another price, was changed by
; another mod: it is left alone. False when the sign is not here, or not ready.
Bool Function PriceSign() Global
	LA_ForSale Sign = FindSign() as LA_ForSale
	If !Sign
		Return False
	ElseIf Sign.IsDisabled()
		Return True
	EndIf
	Int Level = BSC_PriceLevel.Level()
	Message Question = QuestionAt(Level)
	Message Asked = Sign.MainMenu
	If !Question || Asked == Question
		Return True
	EndIf
	; None: the plugin was taken out, then put back.
	If !Asked || Asked == QuestionAt(1) || Asked == QuestionAt(2) || Asked == QuestionAt(3) || (Asked == OwnQuestion() && Sign.Cost == BasePrice())
		Sign.Cost = BSC_PriceLevel.PriceAt(Level, BasePrice())
		Sign.MainMenu = Question
	EndIf
	Return True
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
