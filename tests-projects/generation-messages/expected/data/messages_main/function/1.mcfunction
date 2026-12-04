scoreboard players set #kgvl kgvl.messages_1 7
scoreboard players set #kgvl kgvl.messages_2 3
scoreboard players set #kgvl kgvl.messages_3 -12
execute store success score #kgvl kgvl.messages_4 if score #kgvl kgvl.messages_2 < #kgvl kgvl.messages_1
tellraw @a ["","n = ",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}]
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_1
scoreboard players operation #kgvl kgvl.messages_5 += #kgvl kgvl.messages_2
scoreboard players operation #kgvl kgvl.messages_6 = #kgvl kgvl.messages_2
scoreboard players operation #kgvl kgvl.messages_6 *= #kgvl kgvl.messages_3
tellraw @a ["",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}," + ",{score:{name:"#kgvl",objective:"kgvl.messages_2"}}," = ",{score:{name:"#kgvl",objective:"kgvl.messages_5"}},", ",{score:{name:"#kgvl",objective:"kgvl.messages_2"}}," * ",{score:{name:"#kgvl",objective:"kgvl.messages_3"}}," = ",{score:{name:"#kgvl",objective:"kgvl.messages_6"}}]
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_2
scoreboard players operation #kgvl kgvl.messages_5 += #kgvl kgvl.messages_3
tellraw @a ["",{text:"Sum: ",color:"gold"},{score:{name:"#kgvl",objective:"kgvl.messages_5"}}]
tellraw @a ["","a = ",{score:{name:"#kgvl",objective:"kgvl.messages_2"}},", b = ",{score:{name:"#kgvl",objective:"kgvl.messages_3"}}]
tellraw @a {text:"built ",bold:true,extra:[["",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}]]}
tellraw @a {text:"",italic:true,extra:["italic ",{score:{name:"#kgvl",objective:"kgvl.messages_3"}}]}
tellraw @a {translate:"chat.type.text",with:[["",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}],["","says ",{score:{name:"#kgvl",objective:"kgvl.messages_3"}}]]}
scoreboard players operation #kgvl kgvl.messages_7 = #kgvl kgvl.messages_1
execute store result score #kgvl kgvl.messages_5 run function messages_main:5
tellraw @a {text:"",color:"aqua",extra:["Twice(",{score:{name:"#kgvl",objective:"kgvl.messages_1"}},") = ",{score:{name:"#kgvl",objective:"kgvl.messages_5"}}]}
tellraw @a ["","5"," ","-7"," ","c"," ","True"," ","False"," ","2.5"," ","text"," ","3"," ","4294967295"]
tellraw @a ["","First"," ","Second"," ","7"," ","-2"," ","Last"," ","1"]
tellraw @a ["","[","] [","] [","]"]
tellraw @a ["","KGVL.Text.TextComponent"," ","KGVL.Text.TextColor"," ",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}," ","255"]
execute store success score #kgvl kgvl.messages_5 if score #kgvl kgvl.messages_1 matches 10..
execute store success score #kgvl kgvl.messages_6 unless score #kgvl kgvl.messages_4 matches 1
execute store success score #kgvl kgvl.messages_8 if score #kgvl kgvl.messages_2 matches 3
data modify storage messages:main MessageText.0 set value "False"
execute if score #kgvl kgvl.messages_4 matches 1 run data modify storage messages:main MessageText.0 set value "True"
data modify storage messages:main MessageText.1 set value "False"
execute if score #kgvl kgvl.messages_5 matches 1 run data modify storage messages:main MessageText.1 set value "True"
data modify storage messages:main MessageText.2 set value "False"
execute if score #kgvl kgvl.messages_6 matches 1 run data modify storage messages:main MessageText.2 set value "True"
data modify storage messages:main MessageText.3 set value "False"
execute if score #kgvl kgvl.messages_4 matches 1 run data modify storage messages:main MessageText.3 set value "True"
data modify storage messages:main MessageText.4 set value "False"
execute if score #kgvl kgvl.messages_8 matches 1 run data modify storage messages:main MessageText.4 set value "True"
tellraw @a ["",{storage:"messages:main",nbt:"MessageText.0",interpret:true}," ",{storage:"messages:main",nbt:"MessageText.1",interpret:true}," ",{storage:"messages:main",nbt:"MessageText.2",interpret:true}," ",{storage:"messages:main",nbt:"MessageText.3",interpret:true}," ",{storage:"messages:main",nbt:"MessageText.4",interpret:true}]
scoreboard players set #kgvl kgvl.messages_9 5
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_9
scoreboard players operation #kgvl kgvl.messages_6 = #kgvl kgvl.messages_9
scoreboard players add #kgvl kgvl.messages_9 1
scoreboard players operation #kgvl kgvl.messages_8 = #kgvl kgvl.messages_9
scoreboard players add #kgvl kgvl.messages_9 1
scoreboard players operation #kgvl kgvl.messages_a = #kgvl kgvl.messages_9
scoreboard players add #kgvl kgvl.messages_9 10
tellraw @a ["",{score:{name:"#kgvl",objective:"kgvl.messages_5"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_6"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_8"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_a"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_9"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_9"}}]
scoreboard players operation #kgvl kgvl.messages_7 = #kgvl kgvl.messages_1
execute store result score #kgvl kgvl.messages_5 run function messages_main:5
scoreboard players operation #kgvl kgvl.messages_7 = #kgvl kgvl.messages_1
scoreboard players add #kgvl kgvl.messages_7 1
execute store result score #kgvl kgvl.messages_6 run function messages_main:5
tellraw @a ["",{score:{name:"#kgvl",objective:"kgvl.messages_5"}}," and ",{score:{name:"#kgvl",objective:"kgvl.messages_6"}}]
tellraw @a ["","inner ",{score:{name:"#kgvl",objective:"kgvl.messages_1"}}," and ","constant 5"]
data modify storage messages:main MessageText.0 set value "False"
execute if score #kgvl kgvl.messages_4 matches 1 run data modify storage messages:main MessageText.0 set value "True"
title @a actionbar ["","action bar ",{score:{name:"#kgvl",objective:"kgvl.messages_1"}},", ",{storage:"messages:main",nbt:"MessageText.0",interpret:true}]
scoreboard players set #kgvl kgvl.messages_b 0
function messages_main:2
execute if score #kgvl kgvl.messages_2 matches 1.. run tellraw @a ["","a is positive: ",{score:{name:"#kgvl",objective:"kgvl.messages_2"}}]
scoreboard players set #kgvl kgvl.messages_c 3
execute store result score #kgvl kgvl.messages_d run function messages_main:6
tellraw @a ["","Count(3) = ",{score:{name:"#kgvl",objective:"kgvl.messages_d"}}]
scoreboard players set #kgvl kgvl.messages_e 6
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_e
scoreboard players set #kgvl kgvl.messages_f 1
scoreboard players set #kgvl kgvl.messages_g 2
execute store result score #kgvl kgvl.messages_6 run function messages_main:7
scoreboard players operation #kgvl kgvl.messages_5 -= #kgvl kgvl.messages_6
scoreboard players set #kgvl kgvl.messages_f 3
scoreboard players operation #kgvl kgvl.messages_g = #kgvl kgvl.messages_5
execute store result score #kgvl kgvl.messages_h run function messages_main:7
scoreboard players set #kgvl kgvl.messages_5 1
scoreboard players set #kgvl kgvl.messages_f 2
scoreboard players set #kgvl kgvl.messages_g 3
execute store result score #kgvl kgvl.messages_6 run function messages_main:7
scoreboard players operation #kgvl kgvl.messages_5 += #kgvl kgvl.messages_6
scoreboard players operation #kgvl kgvl.messages_f = #kgvl kgvl.messages_5
scoreboard players set #kgvl kgvl.messages_g 4
execute store result score #kgvl kgvl.messages_i run function messages_main:7
scoreboard players set #kgvl kgvl.messages_5 1
execute store result score #kgvl kgvl.messages_6 run function messages_main:8
scoreboard players operation #kgvl kgvl.messages_5 += #kgvl kgvl.messages_6
scoreboard players operation #kgvl kgvl.messages_f = #kgvl kgvl.messages_5
scoreboard players set #kgvl kgvl.messages_g 7
execute store result score #kgvl kgvl.messages_j run function messages_main:7
execute store result score #kgvl kgvl.messages_f run function messages_main:8
scoreboard players remove #kgvl kgvl.messages_f 1
scoreboard players set #kgvl kgvl.messages_g 2
execute store result score #kgvl kgvl.messages_k run function messages_main:7
function messages_main:3
scoreboard players operation #kgvl kgvl.messages_f = #kgvl kgvl.messages_5
scoreboard players set #kgvl kgvl.messages_g 8
execute store result score #kgvl kgvl.messages_l run function messages_main:7
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_e
scoreboard players set #kgvl kgvl.messages_f 1
scoreboard players set #kgvl kgvl.messages_g 2
execute store result score #kgvl kgvl.messages_6 run function messages_main:7
scoreboard players operation #kgvl kgvl.messages_5 -= #kgvl kgvl.messages_6
scoreboard players operation #kgvl kgvl.messages_5 *= #kgvl kgvl.messages_m
scoreboard players operation #kgvl kgvl.messages_f = #kgvl kgvl.messages_5
scoreboard players set #kgvl kgvl.messages_g 1
execute store result score #kgvl kgvl.messages_n run function messages_main:7
scoreboard players operation #kgvl kgvl.messages_5 = #kgvl kgvl.messages_e
scoreboard players set #kgvl kgvl.messages_f 1
scoreboard players set #kgvl kgvl.messages_g 2
execute store result score #kgvl kgvl.messages_6 run function messages_main:7
scoreboard players operation #kgvl kgvl.messages_5 -= #kgvl kgvl.messages_6
scoreboard players set #kgvl kgvl.messages_f 0
scoreboard players operation #kgvl kgvl.messages_f -= #kgvl kgvl.messages_5
scoreboard players set #kgvl kgvl.messages_g 3
execute store result score #kgvl kgvl.messages_o run function messages_main:7
tellraw @a ["","G: ",{score:{name:"#kgvl",objective:"kgvl.messages_h"}},", ",{score:{name:"#kgvl",objective:"kgvl.messages_i"}},", ",{score:{name:"#kgvl",objective:"kgvl.messages_j"}},", ",{score:{name:"#kgvl",objective:"kgvl.messages_k"}},", ",{score:{name:"#kgvl",objective:"kgvl.messages_l"}},", ",{score:{name:"#kgvl",objective:"kgvl.messages_n"}},", ",{score:{name:"#kgvl",objective:"kgvl.messages_o"}}]
