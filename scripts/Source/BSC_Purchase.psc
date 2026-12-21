ScriptName BSC_Purchase Extends ObjectReference
{Something the player pays for once. The global is the only record of it: everything visible is worked out from it by Apply,
so undoing a purchase is a matter of writing the global back.}

String Property Title Auto
{Name shown in the configuration menu.}
Int Property Price Auto
{In gold.}
GlobalVariable Property Owned Auto
{1 once paid for. Left empty for what comes for free.}
GlobalVariable Property AllFree Auto
{1 while the developer option gives everything away.}
ObjectReference Property Shown Auto
{Enable parent of what the purchase brings in, and with the opposite state of what it clears away.}
MiscObject Property Gold Auto

Message Property Offer Auto
{Receives the price. The first button pays.}
Message Property TooPoorMessage Auto
{Receives the price.}

Bool Function IsOwned()
	Return !Owned || Owned.GetValueInt() == 1
EndFunction

Function SetOwned(Bool abOwned)
	If Owned
		Owned.SetValueInt(abOwned as Int)
	EndIf
EndFunction

Int Function GetPrice()
	If AllFree.GetValueInt() == 1
		Return 0
	EndIf
	Return Price
EndFunction

; True when the player owns it in the end, whether it was paid for now or before.
Bool Function Propose()
	If IsOwned()
		Return True
	EndIf
	If Offer.Show(GetPrice()) != 0
		Return False
	EndIf
	Return Buy()
EndFunction

; False when the player cannot afford it.
Bool Function Buy()
	Int Cost = GetPrice()
	If !Pay(Cost)
		TooPoorMessage.Show(Cost)
		Return False
	EndIf

	SetOwned(True)
	Apply()
	Return True
EndFunction

Bool Function Pay(Int aiCost)
	Actor Player = Game.GetPlayer()
	If Player.GetItemCount(Gold) < aiCost
		Return False
	EndIf
	If aiCost > 0
		Player.RemoveItem(Gold, aiCost)
	EndIf
	Return True
EndFunction

Function Apply()
	Place(IsOwned())
EndFunction

Function Place(Bool abShown)
	If abShown
		Shown.EnableNoWait()
	Else
		Shown.DisableNoWait()
	EndIf
EndFunction
