scoreboard players set #kgvl kgvl.messages_0 7
scoreboard players set #kgvl kgvl.messages_1 3
scoreboard players set #kgvl kgvl.messages_2 -12
execute store success score #kgvl kgvl.messages_3 if score #kgvl kgvl.messages_1 < #kgvl kgvl.messages_0
tellraw @a ["","n = ",{score:{name:"#kgvl",objective:"kgvl.messages_0"}}]
scoreboard players operation #kgvl kgvl.messages_4 = #kgvl kgvl.messages_0
scoreboard players operation #kgvl kgvl.messages_4 += #kgvl kgvl.messages_1
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_1
scoreboard players operation #kgvl kgvl.messages_5 *= #kgvl kgvl.messages_2
tellraw @a ["",{score:{name:"#kgvl",objective:"kgvl.messages_0"}}," + ",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}," = ",{score:{name:"#kgvl",objective:"kgvl.messages_4"}},", ",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}," * ",{score:{name:"#kgvl",objective:"kgvl.messages_2"}}," = ",{score:{name:"#kgvl",objective:"kgvl.messages_5"}}]
scoreboard players operation #kgvl kgvl.messages_4 = #kgvl kgvl.messages_1
scoreboard players operation #kgvl kgvl.messages_4 += #kgvl kgvl.messages_2
tellraw @a ["",{text:"Sum: ",color:"gold"},{score:{name:"#kgvl",objective:"kgvl.messages_4"}}]
tellraw @a ["","a = ",{score:{name:"#kgvl",objective:"kgvl.messages_1"}},", b = ",{score:{name:"#kgvl",objective:"kgvl.messages_2"}}]
tellraw @a {text:"built ",bold:true,extra:[["",{score:{name:"#kgvl",objective:"kgvl.messages_0"}}]]}
tellraw @a {text:"",italic:true,extra:["italic ",{score:{name:"#kgvl",objective:"kgvl.messages_2"}}]}
tellraw @a {translate:"chat.type.text",with:[["",{score:{name:"#kgvl",objective:"kgvl.messages_0"}}],["","says ",{score:{name:"#kgvl",objective:"kgvl.messages_2"}}]]}
scoreboard players operation #kgvl kgvl.messages_6 = #kgvl kgvl.messages_0
execute store result score #kgvl kgvl.messages_4 run function messages_main:3
tellraw @a {text:"",color:"aqua",extra:["Twice(",{score:{name:"#kgvl",objective:"kgvl.messages_0"}},") = ",{score:{name:"#kgvl",objective:"kgvl.messages_4"}}]}
tellraw @a ["","5"," ","-7"," ","c"," ","True"," ","False"," ","2.5"," ","text"," ","3"," ","4294967295"]
tellraw @a ["","First"," ","Second"," ","7"," ","-2"," ","Last"," ","1"]
tellraw @a ["","[","] [","] [","]"]
tellraw @a ["","KGVL.Text.TextComponent"," ","KGVL.Text.TextColor"," ",{score:{name:"#kgvl",objective:"kgvl.messages_0"}}," ","255"]
execute store success score #kgvl kgvl.messages_4 if score #kgvl kgvl.messages_0 matches 10..
execute store success score #kgvl kgvl.messages_5 unless score #kgvl kgvl.messages_3 matches 1
execute store success score #kgvl kgvl.messages_7 if score #kgvl kgvl.messages_1 matches 3
data modify storage messages:main MessageText.0 set value "False"
execute if score #kgvl kgvl.messages_3 matches 1 run data modify storage messages:main MessageText.0 set value "True"
data modify storage messages:main MessageText.1 set value "False"
execute if score #kgvl kgvl.messages_4 matches 1 run data modify storage messages:main MessageText.1 set value "True"
data modify storage messages:main MessageText.2 set value "False"
execute if score #kgvl kgvl.messages_5 matches 1 run data modify storage messages:main MessageText.2 set value "True"
data modify storage messages:main MessageText.3 set value "False"
execute if score #kgvl kgvl.messages_3 matches 1 run data modify storage messages:main MessageText.3 set value "True"
data modify storage messages:main MessageText.4 set value "False"
execute if score #kgvl kgvl.messages_7 matches 1 run data modify storage messages:main MessageText.4 set value "True"
tellraw @a ["",{storage:"messages:main",nbt:"MessageText.0",interpret:true}," ",{storage:"messages:main",nbt:"MessageText.1",interpret:true}," ",{storage:"messages:main",nbt:"MessageText.2",interpret:true}," ",{storage:"messages:main",nbt:"MessageText.3",interpret:true}," ",{storage:"messages:main",nbt:"MessageText.4",interpret:true}]
scoreboard players set #kgvl kgvl.messages_8 5
scoreboard players operation #kgvl kgvl.messages_4 = #kgvl kgvl.messages_8
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_8
scoreboard players add #kgvl kgvl.messages_8 1
scoreboard players operation #kgvl kgvl.messages_7 = #kgvl kgvl.messages_8
scoreboard players add #kgvl kgvl.messages_8 1
scoreboard players operation #kgvl kgvl.messages_9 = #kgvl kgvl.messages_8
scoreboard players add #kgvl kgvl.messages_8 10
tellraw @a ["",{score:{name:"#kgvl",objective:"kgvl.messages_4"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_5"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_7"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_9"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_8"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_8"}}]
scoreboard players operation #kgvl kgvl.messages_6 = #kgvl kgvl.messages_0
execute store result score #kgvl kgvl.messages_4 run function messages_main:3
scoreboard players operation #kgvl kgvl.messages_6 = #kgvl kgvl.messages_0
scoreboard players add #kgvl kgvl.messages_6 1
execute store result score #kgvl kgvl.messages_5 run function messages_main:3
tellraw @a ["",{score:{name:"#kgvl",objective:"kgvl.messages_4"}}," and ",{score:{name:"#kgvl",objective:"kgvl.messages_5"}}]
tellraw @a ["","inner ",{score:{name:"#kgvl",objective:"kgvl.messages_0"}}," and ","constant 5"]
data modify storage messages:main MessageText.0 set value "False"
execute if score #kgvl kgvl.messages_3 matches 1 run data modify storage messages:main MessageText.0 set value "True"
title @a actionbar ["","action bar ",{score:{name:"#kgvl",objective:"kgvl.messages_0"}},", ",{storage:"messages:main",nbt:"MessageText.0",interpret:true}]
scoreboard players set #kgvl kgvl.messages_a 0
function messages_main:2
execute if score #kgvl kgvl.messages_1 matches 1.. run tellraw @a ["","a is positive: ",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}]
scoreboard players set #kgvl kgvl.messages_b 3
execute store result score #kgvl kgvl.messages_c run function messages_main:4
tellraw @a ["","Count(3) = ",{score:{name:"#kgvl",objective:"kgvl.messages_c"}}]
