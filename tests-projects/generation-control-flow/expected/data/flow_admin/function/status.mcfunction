execute if data storage flow:main {Stopped:"f6ea63f19dfe1e67"} run tellraw @s ["","flow: stopped by ",{storage:"flow:main",nbt:"StoppedBy",interpret:true},", build ","f6ea63f19dfe1e67"]
execute if data storage flow:main {Stopped:"f6ea63f19dfe1e67"} run return 2
tellraw @s ["","flow: ended, build ","f6ea63f19dfe1e67"]
return 0
