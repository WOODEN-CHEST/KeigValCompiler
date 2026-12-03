execute if data storage flow:main {Stopped:"fa26172aaae81946"} run tellraw @s ["","flow: stopped by ",{storage:"flow:main",nbt:"StoppedBy",interpret:true},", build ","fa26172aaae81946"]
execute if data storage flow:main {Stopped:"fa26172aaae81946"} run return 2
tellraw @s ["","flow: ended, build ","fa26172aaae81946"]
return 0
