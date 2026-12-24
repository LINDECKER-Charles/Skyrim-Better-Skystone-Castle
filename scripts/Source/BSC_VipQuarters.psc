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
{Names the alias Chosen, like the next one.}
Message Property LaterMessage Auto
{They have a bed, but still follow the player.}
Message Property RefusedMessage Auto
Message Property ResidentMessage Auto
Message Property FullMessage Auto
Message Property EveryoneMessage Auto
{Receives how many were sent and how many still follow the player.}
Message Property NobodyMessage Auto
{Offers to send everyone who stands around. The first button does.}

; What becomes of someone who is sent.
Int Property Sent = 0 AutoReadOnly Hidden
Int Property Later = 1 AutoReadOnly Hidden
Int Property Refused = 2 AutoReadOnly Hidden
Int Property Resident = 3 AutoReadOnly Hidden
Int Property Full = 4 AutoReadOnly Hidden

; The one who is being sent.
Actor Leaving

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
	If !Answer
		Answer = FindAnswer(GiveBed(akWho))
	EndIf
	Answer.Show()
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

Message Function FindAnswer(Int aiResult)
	If aiResult == Sent
		Return SentMessage
	ElseIf aiResult == Later
		Return LaterMessage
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
	Int Waiting = 0
	Bool NoBedLeft = False
	While Count > 0
		Count -= 1
		Int Result = GiveBed(Followers[Count])
		Gone += (Result == Sent) as Int
		Waiting += (Result == Later) as Int
		NoBedLeft = NoBedLeft || Result == Full
	EndWhile
	EndSending(Game.GetPlayer())
	EveryoneMessage.Show(Gone, Waiting)
	If NoBedLeft
		FullMessage.Show()
	EndIf
EndFunction

; None when the alias is empty, or stands for something else.
Actor Function FindFollower(Int aiSlot)
	ReferenceAlias Slot = FollowerQuest.GetNthAlias(aiSlot) as ReferenceAlias
	If !Slot
		Return None
	EndIf
	Return Slot.GetReference() as Actor
EndFunction

; Their bed is kept even when they do not leave at once.
Int Function GiveBed(Actor akWho)
	Int Bed = FindBed(akWho)
	If Bed < 0
		If akWho.IsInFaction(Residents)
			Return Resident
		ElseIf !CanStay(akWho)
			Return Refused
		EndIf
		Bed = FindBed(None)
		If Bed < 0
			Return Full
		EndIf
		OwnerOf(Bed).ForceRefTo(akWho)
		Plaques[Bed].ShowName()
	EndIf

	If akWho.IsPlayerTeammate() && !PartWays(akWho)
		Return Later
	EndIf
	akWho.MoveTo(Spots[Bed])
	Return Sent
EndFunction

; People who follow the player, or would if they were asked: anyone else has something to do elsewhere.
Bool Function CanStay(Actor akWho)
	If akWho.IsDead() || akWho.IsCommandedActor() || akWho.IsChild()
		Return False
	EndIf
	Return akWho.IsPlayerTeammate() || (akWho.IsInFaction(Candidates) && akWho.GetRelationshipRank(Game.GetPlayer()) >= 3)
EndFunction

; ---- Parting ways

; Says the usual words for the player, when the one it would dismiss is known for sure. Some followers come with their own way to leave:
; False for them, the player has to ask.
Bool Function PartWays(Actor akWho)
	DialogueFollowerScript Following = FollowerQuest as DialogueFollowerScript
	If Game.IsPluginInstalled(FrameworkName())
		ReferenceAlias Speaker = FindFrameworkSpeaker()
		; nwsFF_ImportFac: followers with a system of their own. The framework would only drop them from its slots.
		Faction Imported = Game.GetFormFromFile(0x016EB1, FrameworkName()) as Faction
		If !Speaker || !Imported || akWho.IsInFaction(Imported)
			Return False
		EndIf
		Speaker.ForceRefTo(akWho)
		Following.DismissFollower(0, 0)
	ElseIf Following.pFollowerAlias.GetReference() == akWho
		Following.DismissFollower(0, 0)
	ElseIf Following.pAnimalAlias.GetReference() == akWho
		Following.DismissAnimal()
		; The game leaves this mark on the animals that it dismisses.
		akWho.SetPlayerTeammate(False)
	EndIf
	Return !akWho.IsPlayerTeammate()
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
	OwnerOf(aiBed).Clear()
	Plaques[aiBed].ShowName()
	If Who && !Who.IsDead()
		Who.EvaluatePackage()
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
	Return Doing && (Doing == Stay || Doing == Nights[aiBed])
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
	Teach(Player, abBuilt)
	If abBuilt
		If !Player.HasSpell(Sending)
			Player.AddSpell(Sending)
		EndIf
	ElseIf Player.HasSpell(Sending)
		Player.RemoveSpell(Sending)
		Empty()
	EndIf
EndFunction

; BSC_VipAimedSpell comes and goes with the power. The room is applied each time a game is loaded: a save made before the spell learns it there, once.
Function Teach(Actor akPlayer, Bool abBuilt)
	Spell Lesson = Game.GetFormFromFile(0x0F0300, BSC_Hall.PluginName()) as Spell
	If !Lesson || akPlayer.HasSpell(Lesson) == abBuilt
		Return
	ElseIf abBuilt
		akPlayer.AddSpell(Lesson, False)
		Debug.Notification("I learned a spell: " + Lesson.GetName() + ".")
		Return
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
