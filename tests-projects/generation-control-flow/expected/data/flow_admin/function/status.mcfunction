execute if data storage flow:main {Stopped:"532efd9cbad647db"} run tellraw @s ["","flow: stopped by ",{storage:"flow:main",nbt:"StoppedBy",interpret:true},", build ","532efd9cbad647db"]
execute if data storage flow:main {Stopped:"532efd9cbad647db"} run return 2
tellraw @s ["","flow: ended, build ","532efd9cbad647db"]
return 0
