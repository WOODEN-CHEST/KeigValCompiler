execute if score #kgvl kgvl.messages_c matches ..0 run return 0
data modify storage messages:main Stack append value {}
execute store result storage messages:main Stack[-1].5 int 1 run scoreboard players get #kgvl kgvl.messages_c
scoreboard players remove #kgvl kgvl.messages_c 1
execute store result score #kgvl kgvl.messages_q run function messages_main:6
execute store result score #kgvl kgvl.messages_c run data get storage messages:main Stack[-1].5
execute store result storage messages:main Stack[-1].6 int 1 run scoreboard players get #kgvl kgvl.messages_q
scoreboard players remove #kgvl kgvl.messages_c 1
execute store result score #kgvl kgvl.messages_r run function messages_main:6
execute store result score #kgvl kgvl.messages_c run data get storage messages:main Stack[-1].5
execute store result score #kgvl kgvl.messages_q run data get storage messages:main Stack[-1].6
data remove storage messages:main Stack[-1]
scoreboard players add #kgvl kgvl.messages_r 1
execute store success score #kgvl kgvl.messages_s if score #kgvl kgvl.messages_c matches 2..
data modify storage messages:main MessageText.0 set value "False"
execute if score #kgvl kgvl.messages_s matches 1 run data modify storage messages:main MessageText.0 set value "True"
tellraw @a ["","Count(",{score:{name:"#kgvl",objective:"kgvl.messages_c"}},"): ",{score:{name:"#kgvl",objective:"kgvl.messages_q"}}," below, ",{score:{name:"#kgvl",objective:"kgvl.messages_r"}}," again, ",{storage:"messages:main",nbt:"MessageText.0",interpret:true}]
scoreboard players operation #kgvl kgvl.messages_r = #kgvl kgvl.messages_q
return run scoreboard players add #kgvl kgvl.messages_r 1
