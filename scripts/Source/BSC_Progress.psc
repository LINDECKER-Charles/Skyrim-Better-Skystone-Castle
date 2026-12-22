ScriptName BSC_Progress Extends Quest
{Loading sign of the long works: a message at each quarter of what is really done and, for a large change around the player, a black screen.
Whoever works calls Begin, then Step as it goes, then Finish. Calls nest, in one script or in several: one sign stands for all of them.
Nothing here can keep the screen black: the quest watches itself every second, and a loaded game clears everything.
A quest of its own, looked up by FormID: callers test for None, and work without a sign.}

Int Property SaysFrom = 40 AutoReadOnly Hidden
{Steps below which the works are too short to be worth a message.}
Int Property FadesFrom = 100 AutoReadOnly Hidden
{Steps below which the screen never goes dark.}
Int Property MostIdle = 12 AutoReadOnly Hidden
{Seconds without a call after which whoever began is taken for dead. Whoever waits longer than that calls Step(0) meanwhile.}
Int Property MostBlack = 45 AutoReadOnly Hidden
{Seconds after which the picture comes back even though the works go on. A theme switch of today is worth 4 to 7 seconds; three times that, with a
slow machine, stays below.}

; What Dark holds.
Int Property Clear = 0 AutoReadOnly Hidden
Int Property Black = 1 AutoReadOnly Hidden
Int Property Returning = 2 AutoReadOnly Hidden

; None of these relies on an initial value: a save made before this script existed starts them all at 0, False or None.
Int Depth        ; Begin calls still open
Int Total
Int Done
Int Told         ; quarters told so far, plus one: 0 while nothing was said
String What
Bool FadeOver    ; the picture came back during this sign: it does not go dark twice
Int Dark
Cell Room        ; where the player was when the screen went dark
; Changes each time a sign begins or is given up: whoever waited then knows that the screen is no longer theirs.
Int Turn
; Seconds of the game, counted by OnUpdate: they stop in a menu, and mean something after a game is loaded, unlike the clock of the machine.
Int Silent
Int Quiet
Int DarkFor
; The three modifiers are taken off once more when everything is over.
Bool Sweeping

; BSC_ProgressQuest
BSC_Progress Function Get() Global
	Return Game.GetFormFromFile(0x0F0002, BSC_Hall.PluginName()) as BSC_Progress
EndFunction

; asWhat is what the messages name: "Collection Hall" gives "Collection Hall: 50%". aiSteps is the number of Step to come: count what will really
; change. With abFade, a large change goes on behind a black screen while the player is in the castle or its courtyard; the call then returns
; once the screen is black, two seconds later. Never from an open menu: the wait only ends once it closes.
Function Begin(String asWhat, Int aiSteps, Bool abFade)
	Depth += 1
	Silent = 0
	If Depth == 1
		Turn += 1
		What = asWhat
		Total = 0
		Done = 0
		Told = 0
		Quiet = 0
		FadeOver = False
	EndIf
	If aiSteps > 0
		Total += aiSteps
	EndIf
	; Claimed here, before any call lets another script in: only one of them darkens the screen.
	Bool Fade = abFade && !FadeOver && Dark != Black && Total >= FadesFrom
	If Fade
		Dark = Black
		DarkFor = 0
		Room = None
	EndIf

	If !IsRunning()
		Start() ; a quest that starts with the game does not always start in a save made before it existed
	EndIf
	RegisterForSingleUpdate(1.0)
	Say()
	If Fade
		Darken()
	EndIf
EndFunction

; Step(0) only says that the works are still alive.
Function Step(Int aiDone = 1)
	Silent = 0
	If Depth > 0
		Done += aiDone
		Say()
	EndIf
EndFunction

; A call too many is ignored: a loaded game, or the watch, has closed the sign meanwhile.
Function Finish()
	Silent = 0
	If Depth == 0
		Return
	EndIf
	Depth -= 1
	If Depth > 0
		Return
	EndIf

	Int Mine = Turn
	Bool Tells = Told > 0
	String Ended = What
	If Dark == Black
		Utility.Wait(SettleTime(Done))
	EndIf
	If Tells
		Debug.Notification(Ended + ": done")
	EndIf
	; A sign that began meanwhile keeps the screen, and gives it back.
	If Mine == Turn
		Lighten()
	EndIf
EndFunction

; Asked first of all when a game is loaded. A save made while the screen was black holds the modifier; the script that was at work may go on, or not.
Function Loaded()
	Turn += 1
	Depth = 0
	Told = 0
	Dark = Clear
	RemoveAll()
	Sweeping = True
	If !IsRunning()
		Start()
	EndIf
	RegisterForSingleUpdate(2.0)
EndFunction

; From 0 to 99, below 0 when nothing is going on.
Int Function Percent()
	If Depth == 0
		Return -1
	ElseIf Total <= 0
		Return 0
	EndIf
	Int Reached = Done * 100 / Total
	If Reached > 99
		Reached = 99
	EndIf
	Return Reached
EndFunction

; The calls that turn pieces on return before the pieces are there: the more there are, the longer the game needs behind them.
Float Function SettleTime(Int aiDone)
	Float Time = 0.5 + aiDone * 0.01
	If Time > 3.0
		Return 3.0
	EndIf
	Return Time
EndFunction

; Each quarter once, and never two messages within two seconds: the game shows them one after the other, and they would come late. The total may
; grow as calls nest: a quarter already told is not told again.
Function Say()
	If Total < SaysFrom
		Return
	EndIf
	Int Quarter = Percent() / 25
	If Quarter < Told || (Told > 0 && Quiet < 2)
		Return
	EndIf
	Told = Quarter + 1
	Quiet = 0
	If Quarter == 0
		Debug.Notification(What + "...")
	Else
		Debug.Notification(What + ": " + Quarter * 25 + "%")
	EndIf
EndFunction

; The watch. It only runs while a sign is up or the screen is not back to normal.
Event OnUpdate()
	Silent += 1
	Quiet += 1
	DarkFor += 1
	If Silent > MostIdle && (Depth > 0 || Dark == Black)
		; Whoever began never came back: a script error, or a script that a new version of the mod has cut short.
		Turn += 1
		Depth = 0
		Lighten()
	ElseIf Dark == Black && (DarkFor > MostBlack || MustSee())
		Lighten()
	ElseIf Dark == Returning && DarkFor > 3
		Dark = Clear
	EndIf

	If Depth > 0 || Dark != Clear
		RegisterForSingleUpdate(1.0)
	ElseIf Sweeping
		Sweeping = False
		RemoveAll()
	EndIf
EndEvent

; ---- The screen, with the modifiers of the game and in the order in which its carriages use them

; Begin has already claimed the screen. Checked after every call that lets another script in: the sign may have been given up, or the game loaded,
; in the middle, and then the screen must stay as it is.
Function Darken()
	Int Mine = Turn
	Actor Player = Game.GetPlayer()
	Cell Here = Player.GetParentCell()
	Bool Allowed = IsRunning() && IsInCastle(Player) && !Player.IsInCombat()
	If Mine != Turn || Dark != Black
		Return
	ElseIf !Allowed
		Dark = Clear
		Return
	EndIf
	Room = Here
	Sweeping = True
	Back().Remove()
	ToBlack().Apply()
	Utility.Wait(2.0)
	Silent = 0
	If Mine == Turn && Dark == Black
		ToBlack().PopTo(Hold())
	EndIf
EndFunction

Function Lighten()
	If Dark != Black
		Return
	EndIf
	Dark = Returning
	DarkFor = 0
	FadeOver = True
	Hold().PopTo(Back())
	Hold().Remove()
	ToBlack().Remove()
EndFunction

Function RemoveAll()
	ToBlack().Remove()
	Hold().Remove()
	Back().Remove()
EndFunction

; The player walked through a door, or is attacked.
Bool Function MustSee()
	Actor Player = Game.GetPlayer()
	Return Room && (Player.GetParentCell() != Room || Player.IsInCombat())
EndFunction

; 00SkystoneExtLocation: the courtyard. The castle, and every room of this mod, is a location inside it.
Bool Function IsInCastle(Actor akPlayer)
	Location Castle = Game.GetFormFromFile(0x3EEDE2, "SkystoneCastle.esp") as Location
	Return Castle && akPlayer.IsInLocation(Castle)
EndFunction

; FadeToBlackImod
ImageSpaceModifier Function ToBlack()
	Return Game.GetFormFromFile(0x0F756D, "Skyrim.esm") as ImageSpaceModifier
EndFunction

; FadeToBlackHoldImod
ImageSpaceModifier Function Hold()
	Return Game.GetFormFromFile(0x0F756E, "Skyrim.esm") as ImageSpaceModifier
EndFunction

; FadeToBlackBackImod
ImageSpaceModifier Function Back()
	Return Game.GetFormFromFile(0x0F756F, "Skyrim.esm") as ImageSpaceModifier
EndFunction
