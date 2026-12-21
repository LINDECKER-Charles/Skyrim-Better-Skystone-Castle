ScriptName BSC_Purse Hidden
{Gold of the player.}

MiscObject Function Gold() Global
	Return Game.GetFormFromFile(0x00000F, "Skyrim.esm") as MiscObject
EndFunction

; False, and nothing taken, when the player cannot afford it.
Bool Function Pay(Int aiCost) Global
	Actor Player = Game.GetPlayer()
	MiscObject Coins = Gold()
	If Player.GetItemCount(Coins) < aiCost
		Return False
	EndIf
	If aiCost > 0
		Player.RemoveItem(Coins, aiCost)
	EndIf
	Return True
EndFunction
