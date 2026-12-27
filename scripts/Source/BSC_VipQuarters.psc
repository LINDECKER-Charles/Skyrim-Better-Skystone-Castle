ScriptName BSC_VipQuarters Extends Quest
{The followers who have a bed in the VIP Quarters. Each alias is a bed, numbered from 0: it holds its owner and gives them their day
there. It only counts while they do not follow the player, so they go back to their bed by themselves each time they part ways.}

ObjectReference[] Property Spots Auto
{Where the owner of each bed arrives.}
Cell Property Room Auto
BSC_VipPlaque[] Property Plaques Auto
{Name over each bed.}
Package[] Property Nights Auto
{What sends the owner of each bed to sleep.}
Package Property Stay Auto
{What they all do the rest of the time.}
Spell Property Sending Auto
{Power that sends a follower here from anywhere. The player has it as long as the room is built.}
Quest Property FollowerQuest Auto
{DialogueFollower, the quest of the game that handles the followers.}
Faction Property Candidates Auto
{Faction of the ones who accept to follow the player.}
Faction Property Residents Auto
{Faction of the people of the castle: they have a bed already.}
Message Property SentMessage Auto
{Names the alias Chosen.}
Message Property RefusedMessage Auto
Message Property ResidentMessage Auto
Message Property FullMessage Auto
Message Property EveryoneMessage Auto
{Receives how many were sent.}
Message Property NobodyMessage Auto
{Offers to send everyone who stands around. The first button does.}

; What becomes of someone who is sent.
Int Property Sent = 0 AutoReadOnly Hidden
Int Property Refused = 1 AutoReadOnly Hidden
Int Property Resident = 2 AutoReadOnly Hidden
Int Property Full = 3 AutoReadOnly Hidden

; In seconds: some mods bring their follower back two seconds after they are out of sight.
Float Property WatchTime = 5.0 AutoReadOnly Hidden

; The one who is being sent.
Actor Leaving

; The ones who have just left: OnUpdate looks at them once more.
Actor[] Watched

; ---- Sending

; The one that the aimed spell has hit, or that the player looks at when he uses the power: both take the same people. Everyone around when there is nobody.
Function Send(Actor akWho)
	If !akWho
		If NobodyMessage.Show() == 0
			SendEveryone()
		EndIf
		Return
	EndIf

	If !BeginSending(akWho)
		Return
	EndIf

	; The alias after the ones of the beds: the follower that a message is about.
	OwnerOf(Spots.Length).ForceRefTo(akWho)
	Message Answer = FindReason(akWho)
	Int Result = Refused
	If !Answer
		Result = GiveBed(akWho)
		Answer = FindAnswer(Result, akWho)
	EndIf
	; Before they part ways: a framework can take a second for that, and nothing keeps them from leaving any more.
	Answer.Show()
	If Result == Sent
		Leave(akWho)
	EndIf
	EndSending(akWho)
EndFunction

; One at a time: two sendings at once would share the alias that the messages name, the one that the framework dismisses, and the first free bed. A spell in each hand
; hits the same one twice: once is enough. The wait has an end, should a call be lost.
Bool Function BeginSending(Actor akWho)
	Int Tries = 50
	While Leaving && Tries > 0
		If Leaving == akWho
			Return False
		EndIf
		Utility.Wait(0.1)
		Tries -= 1
	EndWhile
	Leaving = akWho
	Return True
EndFunction

; Another one may have stopped waiting for this one.
Function EndSending(Actor akWho)
	If Leaving == akWho
		Leaving = None
	EndIf
EndFunction

Message Function FindAnswer(Int aiResult, Actor akWho)
	If aiResult == Sent
		Return SentMessage
	ElseIf aiResult == Resident && ReturnToPost(akWho)
		Return Game.GetFormFromFile(0x0F0482, BSC_Hall.PluginName()) as Message
	ElseIf aiResult == Resident
		Return ResidentMessage
	ElseIf aiResult == Full
		Return FullMessage
	EndIf
	Return RefusedMessage
EndFunction

; Why someone stays where they are, when there is more to say than GiveBed does; None otherwise. The messages are looked up by FormID, since a save made before
; them leaves a new property empty.
Message Function FindReason(Actor akWho)
	If akWho.IsDead()
		Return Game.GetFormFromFile(0x0F0301, BSC_Hall.PluginName()) as Message
	ElseIf akWho.IsCommandedActor()
		Return Game.GetFormFromFile(0x0F0302, BSC_Hall.PluginName()) as Message
	ElseIf !akWho.IsPlayerTeammate() && IsAnimal(akWho) && FindBed(akWho) < 0
		Return Game.GetFormFromFile(0x0F0303, BSC_Hall.PluginName()) as Message
	EndIf
	Return None
EndFunction

; ActorTypeAnimal: the race bears it, not the actor.
Bool Function IsAnimal(Actor akWho)
	Return akWho.HasKeyword(Game.GetFormFromFile(0x013798, "Skyrim.esm") as Keyword)
EndFunction

; Only the followers who stand in the same place as the player, whose name stands for theirs while they leave.
Function SendEveryone()
	If !BeginSending(Game.GetPlayer())
		Return
	EndIf
	; Listed first: the ones who leave are no longer in the cell.
	Actor[] Followers = new Actor[64]
	Int Count = 0
	Cell Place = Game.GetPlayer().GetParentCell()
	Int Index = Place.GetNumRefs(43)
	While Index > 0 && Count < Followers.Length
		Index -= 1
		Actor Who = Place.GetNthRef(Index, 43) as Actor
		If Who && Who.IsPlayerTeammate()
			Followers[Count] = Who
			Count += 1
		EndIf
	EndWhile

	; Outdoors, the cell stops at a border that nobody sees: the quest knows the ones behind it.
	Index = FollowerQuest.GetNumAliases()
	While Index > 0 && Count < Followers.Length
		Index -= 1
		Actor Known = FindFollower(Index)
		If Known && Known.Is3DLoaded() && Known.IsPlayerTeammate() && Followers.Find(Known) < 0
			Followers[Count] = Known
			Count += 1
		EndIf
	EndWhile

	Int Gone = 0
	Bool NoBedLeft = False
	Index = Count
	While Index > 0
		Index -= 1
		Int Result = GiveBed(Followers[Index])
		If Result == Sent
			Gone += 1
		Else
			Followers[Index] = None
		EndIf
		NoBedLeft = NoBedLeft || Result == Full
	EndWhile
	EveryoneMessage.Show(Gone)
	If NoBedLeft
		FullMessage.Show()
	EndIf

	While Count > 0
		Count -= 1
		If Followers[Count]
			Leave(Followers[Count])
		EndIf
	EndWhile
	EndSending(Game.GetPlayer())
EndFunction

; None when the alias is empty, or stands for something else.
Actor Function FindFollower(Int aiSlot)
	ReferenceAlias Slot = FollowerQuest.GetNthAlias(aiSlot) as ReferenceAlias
	If !Slot
		Return None
	EndIf
	Return Slot.GetReference() as Actor
EndFunction

; Sent means that a bed is theirs: nothing has changed for the others. Someone of the castle who follows the player is a follower like any other.
Int Function GiveBed(Actor akWho)
	If FindBed(akWho) >= 0
		Return Sent
	ElseIf !akWho.IsPlayerTeammate() && akWho.IsInFaction(Residents)
		Return Resident
	ElseIf !CanStay(akWho)
		Return Refused
	EndIf

	Int Bed = FindBed(None)
	If Bed < 0
		Return Full
	EndIf
	OwnerOf(Bed).ForceRefTo(akWho)
	Plaques[Bed].ShowName()
	Return Sent
EndFunction

; Out of the service of the player, then to their bed. The bed was theirs first: whoever has nothing to do once dismissed may be sent home by their own mod.
Function Leave(Actor akWho)
	Int Bed = FindBed(akWho)
	If akWho.IsPlayerTeammate()
		KeeperOf(Bed).Clear()
		PartWays(akWho)
		If akWho.IsPlayerTeammate()
			Hold(Bed)
		EndIf
	EndIf
	akWho.MoveTo(Spots[Bed])
	akWho.EvaluatePackage()
	Watch(akWho)
EndFunction

; Someone hired who is not at work. False for the guests, and for whoever has no contract: they stay where they are.
Bool Function ReturnToPost(Actor akWho)
	BSC_Person Hired = BSC_Works.Get().Household.FindPerson(akWho)
	If !Hired || !Hired.IsOwned()
		Return False
	EndIf
	Hired.GoToPost()
	Return True
EndFunction

; People who follow the player, or would if they were asked: anyone else has something to do elsewhere.
Bool Function CanStay(Actor akWho)
	If akWho.IsDead() || akWho.IsCommandedActor() || akWho.IsChild()
		Return False
	EndIf
	Return akWho.IsPlayerTeammate() || (akWho.IsInFaction(Candidates) && akWho.GetRelationshipRank(Game.GetPlayer()) >= 3)
EndFunction

; ---- Parting ways

; Each system in its own way, so that it knows that they left and can take them back later. Whoever is still a teammate afterwards has one that nobody knows here.
Function PartWays(Actor akWho)
	DialogueFollowerScript Following = FollowerQuest as DialogueFollowerScript
	If Game.IsPluginInstalled(FrameworkName())
		; Someone that the framework borrowed from another mod only leaves its slots there.
		ReferenceAlias Speaker = FindFrameworkSpeaker()
		If Speaker
			Speaker.ForceRefTo(akWho)
			Following.DismissFollower(0, 0)
		EndIf
	ElseIf Following.pFollowerAlias.GetReference() == akWho
		Following.DismissFollower(0, 0)
	ElseIf Following.pAnimalAlias.GetReference() == akWho
		Following.DismissAnimal()
		; The game leaves this mark on the animals that it dismisses.
		akWho.SetPlayerTeammate(False)
	EndIf

	If akWho.IsPlayerTeammate()
		DismissSerana(akWho)
		DismissLeo(akWho)
	EndIf
EndFunction

String Function DawnguardName()
	Return "Dawnguard.esm"
EndFunction

; The quest of Dawnguard that makes Serana follow. When its story does not let her be dismissed, she only stops following: she can be asked again.
Function DismissSerana(Actor akWho)
	DLC1_NPCMentalModelScript Mind = Game.GetFormFromFile(0x002B6E, DawnguardName()) as DLC1_NPCMentalModelScript
	If !Mind || Mind.RNPC.GetReference() != akWho
		Return
	EndIf
	If Mind.CanBeDismissed
		Mind.Dismiss()
	Else
		Mind.DisengageFollowBehavior()
	EndIf
EndFunction

; Leo Belmont, of Dracula's Castle: an alias of his own quest makes him follow, and no framework may take him.
String Function DraculaName()
	Return "DraculasCastle.esp"
EndFunction

; The same state as his own words of farewell leave. Nothing when the alias is not the expected one.
Function DismissLeo(Actor akWho)
	If !Game.IsPluginInstalled(DraculaName())
		Return
	EndIf
	Quest Hunt = Game.GetFormFromFile(0x118555, DraculaName()) as Quest
	GlobalVariable Recruited = Game.GetFormFromFile(0x122853, DraculaName()) as GlobalVariable
	If !Hunt || !Recruited
		Return
	EndIf
	ReferenceAlias Hunter = Hunt.GetAlias(0) as ReferenceAlias
	If !Hunter || Hunter.GetReference() != akWho
		Return
	EndIf

	akWho.StopCombatAlarm()
	akWho.AddToFaction(Game.GetFormFromFile(0x05C84C, "Skyrim.esm") as Faction) ; DismissedFollowerFaction
	akWho.RemoveFromFaction(Game.GetFormFromFile(0x0BD738, "Skyrim.esm") as Faction) ; CurrentHireling
	akWho.SetPlayerTeammate(False)
	akWho.SetActorValue("WaitingForPlayer", 0)
	Recruited.SetValueInt(0)
	Hunter.Clear()
EndFunction

; Nether's Follower Framework. It lets go of whoever is in the alias of the follower the player talks to, not of the one the game knows.
String Function FrameworkName()
	Return "nwsFollowerFramework.esp"
EndFunction

; None when the alias is not the expected one: nobody else must be dismissed by mistake.
ReferenceAlias Function FindFrameworkSpeaker()
	Quest Controller = Game.GetFormFromFile(0x00434F, FrameworkName()) as Quest
	If !Controller
		Return None
	EndIf
	ReferenceAlias Speaker = Controller.GetAlias(2) as ReferenceAlias
	If !Speaker || Speaker.GetName() != "followerSpeaker"
		Return None
	EndIf
	Return Speaker
EndFunction

; ---- The ones who would come back

; Their own mod does not know that they left, and may still tell them to follow. BSC_VipHoldQuest comes before it: whoever is in the alias of their bed there
; stays in the room as long as they wait for the player, which every mod leaves alone. Looked up by FormID: a save made before it has no property for it.
Quest Function Keeper()
	Return Game.GetFormFromFile(0x0F0480, BSC_Hall.PluginName()) as Quest
EndFunction

ReferenceAlias Function KeeperOf(Int aiBed)
	Return Keeper().GetAlias(aiBed) as ReferenceAlias
EndFunction

Bool Function IsHeld(Int aiBed)
	Return KeeperOf(aiBed).GetReference() != None
EndFunction

; In the alias last: OnPackageStart may ask Judge in between, and it only looks at who is held.
Function Hold(Int aiBed)
	If !Keeper().IsRunning()
		Keeper().Start()
	EndIf
	Actor Who = FindOwner(aiBed)
	Who.SetActorValue("WaitingForPlayer", 1)
	Who.StopCombatAlarm()
	Who.SetPlayerTeammate(False)
	KeeperOf(aiBed).ForceRefTo(Who)
	Who.EvaluatePackage()
EndFunction

; To the state in which their own mod still believes them. If it makes them follow, they are a teammate again, as they were.
Function LetGo(Int aiBed)
	KeeperOf(aiBed).Clear()
	Actor Who = FindOwner(aiBed)
	If !Who || Who.IsDead()
		Return
	EndIf
	Who.SetActorValue("WaitingForPlayer", 0)
	Who.EvaluatePackage()
	Utility.Wait(0.5)
	If !Who.IsPlayerTeammate() && !LivesHere(Who, aiBed)
		Who.SetPlayerTeammate(True)
	EndIf
EndFunction

; Asked when the owner of a bed starts something else, and each time a game is loaded. Told to follow, or a teammate again within sight of the player: he took them
; back. A teammate again from afar: their own mod did it alone, as it does when a game is loaded.
Function Judge(Int aiBed)
	Actor Who = FindOwner(aiBed)
	If !Who || !IsHeld(aiBed)
		Return
	EndIf
	If Who.GetActorValue("WaitingForPlayer") != 1
		LetGo(aiBed)
	ElseIf !Who.IsPlayerTeammate()
		Return
	ElseIf Who.Is3DLoaded()
		LetGo(aiBed)
	Else
		Hold(aiBed)
		Who.MoveTo(Spots[aiBed])
	EndIf
EndFunction

Function Watch(Actor akWho)
	If !Watched
		Watched = new Actor[32]
	EndIf
	Int Free = Watched.Find(akWho)
	If Free < 0
		Free = Watched.Find(None)
	EndIf
	If Free >= 0
		Watched[Free] = akWho
	EndIf
	RegisterForSingleUpdate(WatchTime)
EndFunction

; Whoever is not in the room by now, or has something else to do, was called back by their own mod: they are brought again, and held this time.
Event OnUpdate()
	Int Index = Watched.Length
	While Index > 0
		Index -= 1
		Actor Who = Watched[Index]
		Watched[Index] = None
		If Who
			Insist(Who)
		EndIf
	EndWhile
EndEvent

Function Insist(Actor akWho)
	Int Bed = FindBed(akWho)
	If Bed < 0 || akWho.IsDead()
		Return
	EndIf
	Bool Inside = akWho.GetParentCell() == Room
	If Inside && LivesHere(akWho, Bed)
		Return
	ElseIf Inside && akWho.IsPlayerTeammate() && akWho.Is3DLoaded()
		Return ; the player is there, and has just asked them along
	EndIf
	Hold(Bed)
	akWho.MoveTo(Spots[Bed])
EndFunction

; ---- Beds

ReferenceAlias Function OwnerOf(Int aiBed)
	Return GetAlias(aiBed) as ReferenceAlias
EndFunction

Actor Function FindOwner(Int aiBed)
	Return OwnerOf(aiBed).GetReference() as Actor
EndFunction

; The owner of each bed, None for a free one: one question for all of them. The beds are the first aliases of the quest, in order.
Actor[] Function GetOwners()
	Actor[] Owners = new Actor[32]
	Alias[] All = GetAliases()
	Int Index = Spots.Length
	While Index > 0
		Index -= 1
		ReferenceAlias Owner = All[Index] as ReferenceAlias
		If Owner
			Owners[Index] = Owner.GetReference() as Actor
		EndIf
	EndWhile
	Return Owners
EndFunction

; The first free one for None. Below 0 when there is none.
Int Function FindBed(Actor akWho)
	Int Bed = GetOwners().Find(akWho)
	If Bed < Spots.Length
		Return Bed
	EndIf
	Return -1
EndFunction

Int Function CountOwners()
	Actor[] Owners = GetOwners()
	Int Total = 0
	Int Index = Spots.Length
	While Index > 0
		Index -= 1
		Total += (Owners[Index] != None) as Int
	EndWhile
	Return Total
EndFunction

Function Release(Int aiBed)
	Actor Who = FindOwner(aiBed)
	If IsHeld(aiBed)
		LetGo(aiBed)
	EndIf
	OwnerOf(aiBed).Clear()
	Plaques[aiBed].ShowName()
	If Who && !Who.IsDead()
		Who.EvaluatePackage()
	EndIf
EndFunction

; Someone who is no longer of the castle leaves their bed too.
Function Forget(Actor akWho)
	Int Bed = FindBed(akWho)
	If Bed >= 0
		Release(Bed)
	EndIf
EndFunction

; They set off for their bed when they part ways with the player. Once out of sight, they have arrived: the way may be long. The plates ask
; again when the player comes in: whoever was already out of sight when they parted ways has nothing else to bring them here.
Function Arrive(Int aiBed)
	Actor Who = FindOwner(aiBed)
	If LivesHere(Who, aiBed) && Who.GetParentCell() != Room
		Who.MoveTo(Spots[aiBed])
	EndIf
EndFunction

; Neither on the road with the player, nor busy with what a quest asks of them.
Bool Function LivesHere(Actor akWho, Int aiBed)
	If !akWho || akWho.IsDead() || akWho.IsPlayerTeammate()
		Return False
	EndIf
	Package Doing = akWho.GetCurrentPackage()
	Return Doing && (Doing == Stay || Doing == Nights[aiBed] || Doing == Game.GetFormFromFile(0x0F0481, BSC_Hall.PluginName()))
EndFunction

; ---- Room

Function Apply(Bool abBuilt)
	; A quest that starts with the game does not always start in a save made before it existed.
	If !IsRunning()
		Start()
	EndIf

	; A call that a save has lost would keep this one from being sent.
	Leaving = None
	Actor Player = Game.GetPlayer()
	If abBuilt
		GiveSpells()
		JudgeAll()
		Return
	EndIf
	Teach(Player, False)
	If Player.HasSpell(Sending)
		Player.RemoveSpell(Sending)
		Empty()
	EndIf
EndFunction

; The spell and the power. Also asked by the tome of the room. False when the player has both already.
Bool Function GiveSpells()
	Actor Player = Game.GetPlayer()
	Bool Taught = Teach(Player, True)
	If !Player.HasSpell(Sending)
		Player.AddSpell(Sending)
		Return True
	EndIf
	Return Taught
EndFunction

Function JudgeAll()
	If !Keeper().IsRunning()
		Keeper().Start()
		Return
	EndIf
	Int Index = Spots.Length
	While Index > 0
		Index -= 1
		Judge(Index)
	EndWhile
EndFunction

; BSC_VipAimedSpell comes and goes with the power. The room is applied each time a game is loaded: a save made before the spell learns it there, once.
; False when nothing changes.
Bool Function Teach(Actor akPlayer, Bool abBuilt)
	Spell Lesson = Game.GetFormFromFile(0x0F0300, BSC_Hall.PluginName()) as Spell
	If !Lesson || akPlayer.HasSpell(Lesson) == abBuilt
		Return False
	ElseIf abBuilt
		akPlayer.AddSpell(Lesson, False)
		Debug.Notification("I learned a spell: " + Lesson.GetName() + ".")
		Return True
	EndIf

	; Out of both hands first: a spell still in one of them would send people to a closed room.
	Int Hand = 2
	While Hand > 0
		Hand -= 1
		If akPlayer.GetEquippedSpell(Hand) == Lesson
			akPlayer.UnequipSpell(Lesson, Hand)
		EndIf
	EndWhile
	akPlayer.RemoveSpell(Lesson)
	Return True
EndFunction

; The room is taken back: nobody may stay behind its boards.
Function Empty()
	Int Index = Spots.Length
	While Index > 0
		Index -= 1
		Actor Who = FindOwner(Index)
		If Who
			Bool Lived = LivesHere(Who, Index) || (!Who.IsPlayerTeammate() && Who.GetParentCell() == Room)
			Release(Index)
			If Lived
				Who.MoveToMyEditorLocation()
			EndIf
		EndIf
	EndWhile
EndFunction
