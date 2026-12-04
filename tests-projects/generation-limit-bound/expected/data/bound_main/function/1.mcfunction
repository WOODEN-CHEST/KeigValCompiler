scoreboard players set #kgvl kgvl.bound_1 -1
execute store result score #kgvl kgvl.bound_2 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_1 -2
execute store result score #kgvl kgvl.bound_3 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_1 -3
execute store result score #kgvl kgvl.bound_4 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_1 -4
execute store result score #kgvl kgvl.bound_5 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_1 -5
execute store result score #kgvl kgvl.bound_6 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_1 -6
execute store result score #kgvl kgvl.bound_7 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_1 -7
execute store result score #kgvl kgvl.bound_8 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_1 8
execute store result score #kgvl kgvl.bound_9 run function bound_main:2
tellraw @a ["","Totals: ",{score:{name:"#kgvl",objective:"kgvl.bound_2"}},", ",{score:{name:"#kgvl",objective:"kgvl.bound_3"}},", ",{score:{name:"#kgvl",objective:"kgvl.bound_4"}},", ",{score:{name:"#kgvl",objective:"kgvl.bound_5"}},", ",{score:{name:"#kgvl",objective:"kgvl.bound_6"}},", ",{score:{name:"#kgvl",objective:"kgvl.bound_7"}},", ",{score:{name:"#kgvl",objective:"kgvl.bound_8"}}," and ",{score:{name:"#kgvl",objective:"kgvl.bound_9"}}]
