ScriptName BSC_Study Extends BSC_Service
{Reading desk of the library, or master of the training yard: raises a skill by one point, for a fee that grows with the skill.}

Message[] Property Menus Auto
{One per school: one button per skill, then one to go back. With several schools, SchoolMenu comes first.}
Message Property SchoolMenu Auto
{One button per school, then one to leave. Left empty with a single school.}
String[] Property Skills Auto
{Names used by the game, all the schools one after the other.}
Int Property SkillsPerSchool = 6 Auto
Int Property HighestLevel = 75 Auto
{Beyond it, there is nothing left to learn here.}
Int Property FeePerLevel = 10 Auto
Message Property ConfirmMessage Auto
{Receives the level and the fee. The first button pays.}
Message Property TooPoorMessage Auto
{Receives the fee.}
Message Property MasteredMessage Auto

Bool Function Serve()
	Int School = 0
	If SchoolMenu
		School = SchoolMenu.Show()
		If School < 0 || School >= Menus.Length
			Return False
		EndIf
	EndIf

	Int Choice = Menus[School].Show()
	If Choice < 0 || Choice >= SkillsPerSchool
		Return False
	EndIf
	Return Teach(Skills[School * SkillsPerSchool + Choice])
EndFunction

Bool Function Teach(String asSkill)
	Int Level = Game.GetPlayer().GetBaseActorValue(asSkill) as Int
	If Level >= HighestLevel
		MasteredMessage.Show()
		Return False
	EndIf

	Int Fee = Level * FeePerLevel
	If ConfirmMessage.Show(Level, Fee) != 0
		Return False
	EndIf
	If !BSC_Purse.Pay(Fee)
		TooPoorMessage.Show(Fee)
		Return False
	EndIf
	Game.IncrementSkill(asSkill)
	Return True
EndFunction
