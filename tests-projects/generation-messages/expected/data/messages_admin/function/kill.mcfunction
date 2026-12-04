function messages_main:f
data modify storage messages:main Stopped set value "5d5d43c11ccfe362"
data modify storage messages:main StoppedBy set value "kill"
say messages: killed. It stays stopped until "function messages_admin:resume" runs.
