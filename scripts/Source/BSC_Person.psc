ScriptName BSC_Person Extends BSC_Purchase
{Someone who can be hired, for good: the price is paid once. Shown is the person.}

Actor Property Who Auto
BSC_Purchase Property Quarters Auto
{Section where they work or sleep. Left empty when they need none.}
Message Property NoQuartersMessage Auto
ObjectReference Property Post Auto
{Where they appear. Left empty when they appear where the castle placed them.}
Bool Property IsCompanion = False Auto
{True for the ones who follow the player when asked, once hired.}
Faction Property Followers Auto
{Faction of the ones who accept to follow the player.}
Message Property FollowingMessage Auto
{Refuses to dismiss someone who is following the player.}
Message Property DismissMessage Auto
{Asks before the contract ends. Receives the price to hire them again. The first button ends it.}

; Their contract waits while the section they need is taken back.
Bool Function IsOwned()
	Return Parent.IsOwned() && (!Quarters || Quarters.IsOwned())
EndFunction

Bool Function Propose()
	If !IsOwned() && Quarters && !Quarters.IsOwned()
		NoQuartersMessage.Show()
		Return False
	EndIf
	Return Parent.Propose()
EndFunction

Bool Function Buy()
	BSC_Works.Get().Household.Settle()
	Return Parent.Buy()
EndFunction

; The game would keep the player from ever taking someone else along.
Function Dismiss()
	If Who.IsPlayerTeammate()
		FollowingMessage.Show()
		Return
	EndIf
	If DismissMessage.Show(GetPrice()) != 0
		Return
	EndIf
	BSC_Works.Get().Household.Settle()
	SetOwned(False)
	Apply()
	CountLater()
EndFunction

; They leave by themselves afterwards, as their day goes on.
Function Summon(ObjectReference akPlace)
	Who.MoveTo(akPlace)
EndFunction

Bool Function IsAround()
	Return IsOwned()
EndFunction

; Whoever follows the player stays as they are until they part ways.
Function Apply()
	AcceptToFollow(IsCompanion && IsOwned())
	If Who.IsPlayerTeammate()
		Return
	EndIf

	Bool Around = IsAround()
	If Around && Post && Who.IsDisabled()
		Who.MoveTo(Post)
	EndIf
	Place(Around)
	If Around
		Who.EvaluatePackage()
	EndIf
EndFunction

; Being there and being hired are two things: an adventurer waits in the hall without a contract. Whoever follows the player stays as they are.
Bool Function IsUpToDate()
	If IsCompanion && Who.IsInFaction(Followers) != IsOwned()
		Return False
	EndIf
	Return Shown.IsDisabled() != IsAround() || Who.IsPlayerTeammate()
EndFunction

; The usual words to ask someone along need both.
Function AcceptToFollow(Bool abAccept)
	If !abAccept
		Who.RemoveFromFaction(Followers)
		Return
	EndIf

	Actor Player = Game.GetPlayer()
	Who.SetFactionRank(Followers, 0)
	If Who.GetRelationshipRank(Player) < 3
		Who.SetRelationshipRank(Player, 3)
	EndIf
EndFunction
