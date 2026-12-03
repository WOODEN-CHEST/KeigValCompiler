execute if data storage recursion:main {Stopped:"3bfdacd5b4673c7c"} run tellraw @s ["","recursion: stopped by ",{storage:"recursion:main",nbt:"StoppedBy",interpret:true},", build ","3bfdacd5b4673c7c"]
execute if data storage recursion:main {Stopped:"3bfdacd5b4673c7c"} run return 2
tellraw @s ["","recursion: ended, build ","3bfdacd5b4673c7c"]
return 0
