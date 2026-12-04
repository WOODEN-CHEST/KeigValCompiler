execute unless score #kgvl kgvl.messages_b matches ..2 run return 0
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_b
scoreboard players operation #kgvl kgvl.messages_5 *= #kgvl kgvl.messages_b
tellraw @a ["","round ",{score:{name:"#kgvl",objective:"kgvl.messages_b"}}," of 3, ",{score:{name:"#kgvl",objective:"kgvl.messages_5"}}]
scoreboard players add #kgvl kgvl.messages_b 1
function messages_main:2
