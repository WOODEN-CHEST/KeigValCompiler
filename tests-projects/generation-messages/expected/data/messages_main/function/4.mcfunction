execute if score #kgvl kgvl.messages_b matches ..0 run return 0
data modify storage messages:main Stack append value {}
execute store result storage messages:main Stack[-1].5 int 1 run scoreboard players get #kgvl kgvl.messages_b
scoreboard players remove #kgvl kgvl.messages_b 1
execute store result score #kgvl kgvl.messages_f run function messages_main:4
execute store result score #kgvl kgvl.messages_b run data get storage messages:main Stack[-1].5
execute store result storage messages:main Stack[-1].6 int 1 run scoreboard players get #kgvl kgvl.messages_f
scoreboard players remove #kgvl kgvl.messages_b 1
execute store result score #kgvl kgvl.messages_g run function messages_main:4
execute store result score #kgvl kgvl.messages_b run data get storage messages:main Stack[-1].5
execute store result score #kgvl kgvl.messages_f run data get storage messages:main Stack[-1].6
data remove storage messages:main Stack[-1]
scoreboard players add #kgvl kgvl.messages_g 1
execute store success score #kgvl kgvl.messages_h if score #kgvl kgvl.messages_b matches 2..
data modify storage messages:main MessageText.0 set value "False"
execute if score #kgvl kgvl.messages_h matches 1 run data modify storage messages:main MessageText.0 set value "True"
tellraw @a ["","Count(",{score:{name:"#kgvl",objective:"kgvl.messages_b"}},"): ",{score:{name:"#kgvl",objective:"kgvl.messages_f"}}," below, ",{score:{name:"#kgvl",objective:"kgvl.messages_g"}}," again, ",{storage:"messages:main",nbt:"MessageText.0",interpret:true}]
scoreboard players operation #kgvl kgvl.messages_g = #kgvl kgvl.messages_f
return run scoreboard players add #kgvl kgvl.messages_g 1
