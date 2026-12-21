ScriptName BSC_BountyBook Extends BSC_Service
{Book of the gatehouse: an envoy settles the bounty of the player in any hold, without a trip to its jail.}

Message Property Menu Auto
{One button per hold, then one to leave.}
Faction[] Property Holds Auto
{Crime factions, in the order of the buttons.}
Int Property EnvoyFee = 100 Auto
Message Property ConfirmMessage Auto
{Receives the bounty and the fee. The first button pays.}
Message Property CleanMessage Auto
Message Property TooPoorMessage Auto
{Receives the total.}

Bool Function Serve()
	Int Hold = Menu.Show()
	If Hold < 0 || Hold >= Holds.Length
		Return False
	EndIf
	Return Settle(Holds[Hold])
EndFunction

Bool Function Settle(Faction akHold)
	Int Bounty = akHold.GetCrimeGold()
	If Bounty <= 0
		CleanMessage.Show()
		Return False
	EndIf
	If ConfirmMessage.Show(Bounty, EnvoyFee) != 0
		Return False
	EndIf
	If !BSC_Purse.Pay(Bounty + EnvoyFee)
		TooPoorMessage.Show(Bounty + EnvoyFee)
		Return False
	EndIf
	akHold.SetCrimeGold(0)
	akHold.SetCrimeGoldViolent(0)
	Return True
EndFunction
