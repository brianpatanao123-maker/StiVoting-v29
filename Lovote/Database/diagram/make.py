NAVY="#0B2545"; BLUE="#0A5CA8"; LIGHT="#EAF3FC"; YEL="#FFD200"; GREY="#5A6A82"
T = {
 "Courses": [("CourseCode","NVARCHAR(10)","PK",""),("CourseName","NVARCHAR(150)","",""),("Department","NVARCHAR(30)","","College / Basic Education"),("YearLevels","NVARCHAR(30)","","e.g. 1,2,3,4 · 11,12"),("SortOrder","INT","","")],
 "Voters": [("VoterId","CHAR(11)","PK","02000xxxxxx"),("FullName","NVARCHAR(150)","",""),("CourseCode","NVARCHAR(10)","FK",""),("Department","NVARCHAR(30)","",""),("YearLevel","INT","",""),("Section","NVARCHAR(10)","","Block A-101 / Section"),("CodeHash","NVARCHAR(200)","","hashed code"),("CodeEncrypted","NVARCHAR(MAX)","","null"),("HasVoted","BIT","","default 0"),("VotedAt","DATETIME2(0)","","null"),("TicketNo","NVARCHAR(20)","UQ","null")],
 "Positions": [("PositionId","INT","PK",""),("PositionName","NVARCHAR(100)","",""),("PositionType","NVARCHAR(20)","","Officer / Representative"),("SortOrder","INT","",""),("Department","NVARCHAR(30)","","null = both"),("CourseCode","NVARCHAR(10)","FK","null = all programs"),("YearLevel","INT","","null = all levels")],
 "Partylists": [("PartylistId","INT","PK",""),("PartylistName","NVARCHAR(100)","",""),("ShortName","NVARCHAR(20)","",""),("Color","CHAR(7)","",""),("Motto","NVARCHAR(300)","","")],
 "Candidates": [("CandidateId","INT","PK",""),("CandidateName","NVARCHAR(150)","",""),("PositionId","INT","FK",""),("PartylistId","INT","FK","null = Independent"),("CourseCode","NVARCHAR(10)","FK",""),("YearLevel","INT","",""),("Section","NVARCHAR(10)","",""),("PhotoUrl","NVARCHAR(300)","","null"),("Platform","NVARCHAR(1000)","","")],
 "VoteTallies": [("TallyId","INT","PK","IDENTITY(1,1)"),("PositionId","INT","FK",""),("CandidateId","INT","FK","null = Abstain"),("VoteCount","INT","","≥ 0 · no voter stored")],
 "RemovedVoters": [("VoterId","CHAR(11)","PK",""),("FullName","NVARCHAR(150)","",""),("TicketNo","NVARCHAR(20)","","null"),("VotedAt","DATETIME2(0)","","null"),("RemovedAt","DATETIME2(0)","","")],
 "ElectionSettings": [("SettingsId","INT","PK","always 1"),("ElectionName","NVARCHAR(200)","",""),("SchoolYear","NVARCHAR(50)","",""),("Campus","NVARCHAR(100)","",""),("ElectionDate","DATE","",""),("VotingOpens","TIME(0)","",""),("VotingCloses","TIME(0)","",""),("VotingStatus","NVARCHAR(10)","","Draft / Open / Closed"),("SchemaVersion","INT","",""),("NextId","INT","",""),("NextTicket","INT","","")],
 "Admins": [("Username","NVARCHAR(50)","PK",""),("FullName","NVARCHAR(100)","",""),("PasswordHash","NVARCHAR(200)","","hashed")],
 "DataProtectionKeys": [("FriendlyName","NVARCHAR(200)","PK",""),("KeyXml","NVARCHAR(MAX)","","")],
}
def esc(s): return s.replace("&","&amp;").replace("<","&lt;").replace(">","&gt;")
def table(name):
    rows=[f'<TR><TD COLSPAN="4" BGCOLOR="{NAVY}" ALIGN="LEFT" CELLPADDING="7"><FONT COLOR="white" POINT-SIZE="15"><B>{name}</B></FONT></TD></TR>']
    for i,(c,ty,k,note) in enumerate(T[name]):
        bg = "#FFF8D6" if k=="PK" else ("#EAF3FC" if k=="FK" else ("#FFFFFF" if i%2==0 else "#F6F8FB"))
        kc = {"PK":"#8A5A00","FK":BLUE,"UQ":"#0F8A5F"}.get(k,GREY)
        cname = f"<B>{c}</B>" if k=="PK" else c
        rows.append(f'<TR><TD PORT="{c}" BGCOLOR="{bg}" ALIGN="LEFT" WIDTH="22">{f'<FONT COLOR="{kc}" POINT-SIZE="10"><B>{k}</B></FONT>' if k else " "}</TD>'
                    f'<TD BGCOLOR="{bg}" ALIGN="LEFT">{cname}</TD><TD BGCOLOR="{bg}" ALIGN="LEFT"><FONT COLOR="{GREY}">{ty}</FONT></TD>'
                    f'<TD BGCOLOR="{bg}" ALIGN="LEFT" PORT="{c}_r">{f'<FONT COLOR="{GREY}" POINT-SIZE="10"><I>{esc(note)}</I></FONT>' if note else " "}</TD></TR>')
    return f'{name} [label=<<TABLE BORDER="1" COLOR="{BLUE}" CELLBORDER="0" CELLSPACING="0" CELLPADDING="5">{"".join(rows)}</TABLE>>];'
E=[ # parent, pk, child, fk, nullable fk, label
 ("Courses","CourseCode","Voters","CourseCode",False,"FK_Voters_Courses"),
 ("Courses","CourseCode","Candidates","CourseCode",False,"FK_Candidates_Courses"),
 ("Courses","CourseCode","Positions","CourseCode",True,"FK_Positions_Courses"),
 ("Positions","PositionId","Candidates","PositionId",False,"FK_Candidates_Positions"),
 ("Partylists","PartylistId","Candidates","PartylistId",True,"FK_Candidates_Partylists"),
 ("Positions","PositionId","VoteTallies","PositionId",False,"FK_VoteTallies_Positions"),
 ("Candidates","CandidateId","VoteTallies","CandidateId",True,"FK_VoteTallies_Candidates"),
]
out=[f'digraph StiVotingDB {{ graph [rankdir=TB, splines=spline, nodesep=0.45, ranksep=0.9, newrank=true, pad=0.4, bgcolor="white", fontname="Segoe UI,Arial", labelloc=t, fontsize=24, fontcolor="{NAVY}",',
     f' label=<<B>StiVotingDB</B> — Table Diagram<BR/><FONT POINT-SIZE="13" COLOR="{GREY}">Microsoft SQL Server · STI Voting System · PK = primary key, FK = foreign key, UQ = unique</FONT><BR/> >];',
     f' node [shape=plaintext, fontname="Segoe UI,Arial", fontsize=12, fontcolor="{NAVY}"];',
     f' edge [color="{NAVY}", penwidth=1.4, dir=both, fontname="Segoe UI,Arial", fontsize=10, fontcolor="{GREY}"];']
for n in ["Courses","Partylists","Positions","Voters","Candidates","VoteTallies","RemovedVoters"]: out.append(table(n))
out.append("{ rank=same; Courses; Partylists; }")
out.append("{ rank=same; Voters; Positions; }")
out.append("{ rank=same; Candidates; RemovedVoters; }")
out.append(f'subgraph cluster_other {{ label=<<B>Settings &amp; security tables</B> (no foreign keys)>; fontsize=14; fontcolor="{GREY}"; style="rounded,dashed"; color="#B9C6D8"; margin=16;')
for n in ["ElectionSettings","Admins","DataProtectionKeys"]: out.append(table(n))
out.append('{ rank=same; ElectionSettings; Admins; DataProtectionKeys; } ElectionSettings -> Admins -> DataProtectionKeys [style=invis, dir=none]; }')
for p,pk,c,fk,nul,lab in E:
    out.append(f'{p}:{pk}_r:e -> {c}:{fk}:w [arrowtail="{ "teeodot" if nul else "teetee"}", arrowhead="crowodot", xlabel="{lab}"];')
out.append(f'Voters:VoterId_r:e -> RemovedVoters:VoterId:w [style=dashed, color="#8B98AD", arrowtail=none, arrowhead=none, xlabel="same VoterId if a voted\nstudent is removed (no FK)"];')
# keep the "other" group to the right
out.append('VoteTallies -> ElectionSettings [style=invis, dir=none]; RemovedVoters -> Admins [style=invis, dir=none];')
out.append('}')
open("erd.dot","w").write("\n".join(out))
