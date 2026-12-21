ScriptName BSC_Decor Extends BSC_Purchase
{One style of decoration. It is paid for once, for the whole castle: every room then puts it on display or not, on its own.}

; First button of the offer. The next ones are: look around, leave.
Int Property AnswerBuy = 0 AutoReadOnly Hidden
Int Property AnswerLookAround = 1 AutoReadOnly Hidden

; Nothing in the castle depends on the style alone: the rooms show it.
Function Apply()
EndFunction
