ScriptName BSC_Person Extends BSC_Purchase
{Someone who can be hired, for good: the price is paid once. Shown is the person. The linked marker, on while they are hired, takes their page off the notice boards.}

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

; Paid for, even while their section is taken back: nobody offers them for hire again.
Bool Function IsHired()
	Return Parent.IsOwned()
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
	If Who.IsDead() && Game.GetPlayer().GetItemCount(BSC_Purse.Gold()) >= GetPrice()
		Replace()
	EndIf
	Return Parent.Buy()
EndFunction

; Hired again after their death. What was left on them goes to the sideboard of gifts first: coming back may empty their bag.
Function Replace()
	Who.RemoveAllItems(BSC_Works.Get().Household.GiftChest, True, True)
	Who.Resurrect()
	Who.Disable()
	Who.MoveToMyEditorLocation()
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
	BSC_Works.Get().Vips.Forget(Who)
	Apply()
	CountLater()
EndFunction

; They leave by themselves afterwards, as their day goes on.
Function Summon(ObjectReference akPlace)
	Who.MoveTo(akPlace)
EndFunction

Function GoToPost()
	If Post
		Who.MoveTo(Post)
	Else
		Who.MoveToMyEditorLocation()
	EndIf
	Who.EvaluatePackage()
EndFunction

Bool Function IsAround()
	Return IsOwned()
EndFunction

; The page on the boards, and what is activated over it, follow the marker the other way round.
Function ShowPage()
	ObjectReference Hired = GetLinkedRef()
	If !Hired
		Return
	ElseIf IsHired()
		Hired.EnableNoWait()
	Else
		Hired.DisableNoWait()
	EndIf
EndFunction

; Death ends the contract: their page comes back on the boards. The body stays where it is, with what it carries.
Function EndByDeath()
	If IsHired()
		BSC_Works.Get().Household.Settle()
		SetOwned(False)
		CountLater()
	EndIf
	ShowPage()
EndFunction

; Whoever follows the player stays as they are until they part ways.
Function Apply()
	If Who.IsDead()
		EndByDeath()
		Return
	EndIf
	ShowPage()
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
	ObjectReference Hired = GetLinkedRef()
	If Hired && Hired.IsDisabled() == IsHired()
		Return False
	ElseIf Who.IsDead()
		Return !IsHired()
	EndIf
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
