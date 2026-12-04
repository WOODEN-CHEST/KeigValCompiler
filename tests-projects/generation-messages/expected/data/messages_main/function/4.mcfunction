scoreboard players set #kgvl kgvl.messages_5 1
scoreboard players set #kgvl kgvl.messages_f 5
scoreboard players set #kgvl kgvl.messages_g 6
execute store result score #kgvl kgvl.messages_6 run function messages_main:7
scoreboard players operation #kgvl kgvl.messages_5 += #kgvl kgvl.messages_6
