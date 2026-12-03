execute unless score #kgvl kgvl.messages_a matches ..2 run return 0
scoreboard players operation #kgvl kgvl.messages_4 = #kgvl kgvl.messages_a
scoreboard players operation #kgvl kgvl.messages_4 *= #kgvl kgvl.messages_a
tellraw @a ["","round ",{score:{name:"#kgvl",objective:"kgvl.messages_a"}}," of 3, ",{score:{name:"#kgvl",objective:"kgvl.messages_4"}}]
scoreboard players add #kgvl kgvl.messages_a 1
function messages_main:2
