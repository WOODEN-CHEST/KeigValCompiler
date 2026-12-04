tellraw @a ["","G ",{score:{name:"#kgvl",objective:"kgvl.messages_f"}}," ",{score:{name:"#kgvl",objective:"kgvl.messages_g"}}]
scoreboard players operation #kgvl kgvl.messages_t = #kgvl kgvl.messages_f
return run scoreboard players operation #kgvl kgvl.messages_t += #kgvl kgvl.messages_g
