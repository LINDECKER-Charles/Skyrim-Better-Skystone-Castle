ScriptName BSC_Purchase Extends ObjectReference
{Something the player pays for once. The global is the only record of it: everything visible is worked out from it by Apply,
so undoing a purchase is a matter of writing the global back.}

String Property Title Auto
{Name shown in the configuration menu.}
Int Property Price Auto
{In gold, at the prices as made. GetPrice tells what is asked.}
GlobalVariable Property Owned Auto
{1 once paid for. Left empty for what comes for free.}
GlobalVariable Property AllFree Auto
{1 while the developer option gives everything away.}
ObjectReference Property Shown Auto
{Enable parent of what the purchase brings in, and with the opposite state of what it clears away.}

Message Property Offer Auto
{Receives the price. The first button pays.}
Message Property TooPoorMessage Auto
{Receives the price.}

; For whatever shows it to the player.
String Function GetTitle()
	Return Title
EndFunction

Bool Function IsOwned()
	Return !Owned || Owned.GetValueInt() == 1
EndFunction

Function SetOwned(Bool abOwned)
	If Owned
		Owned.SetValueInt(abOwned as Int)
		BSC_Works Works = BSC_Works.Get()
		If Works
			Works.Purchased = Works.Purchased + 1
		EndIf
	EndIf
EndFunction

Function CountLater()
	BSC_Works Works = BSC_Works.Get()
	If Works
		Works.CountSoon()
	EndIf
EndFunction

; Works on the record: what is paid for may still wait for something else.
Function Toggle()
	SetOwned(Owned && Owned.GetValueInt() != 1)
EndFunction

; What is asked for now, at the level that the player chose. Whoever tells or takes the price asks here.
Int Function GetPrice()
	If AllFree.GetValueInt() == 1
		Return 0
	EndIf
	Return BSC_PriceLevel.Scale(Price)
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
	If !BSC_Purse.Pay(Cost)
		TooPoorMessage.Show(Cost)
		Return False
	EndIf

	SetOwned(True)
	Apply()
	CountLater()
	Return True
EndFunction

Function Apply()
	Place(IsOwned())
EndFunction

; False when Apply has something to change. It reads what Apply decides from: a script that decides otherwise there says so here too.
Bool Function IsUpToDate()
	Return Shown && Shown.IsDisabled() != IsOwned()
EndFunction

Function Place(Bool abShown)
	If abShown
		Shown.EnableNoWait()
	Else
		Shown.DisableNoWait()
	EndIf
EndFunction

; The gold spent is not given back. Reset is already a function of every reference.
Function StartOver()
	SetOwned(False)
EndFunction
