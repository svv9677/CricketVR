/// The twelve Test-playing nations: each one's last announced T20 squad as of December 2026, made up to
/// sixteen where fewer were named. How a line reads: TeamBook.
public static partial class TeamBook
{
    private const string Nations = @"
# ind | India | IND | Blue and orange | 1E5FD0 | 1E5FD0 | FF7A1A
+Abhishek Sharma | L A SLA
+Vaibhav Sooryavanshi | L B SLA
+Ishan Kishan | L W -
+Shreyas Iyer | R Bc LB
+Tilak Varma | L B OB
+Shivam Dube | L A RM
Prabhsimran Singh | R W -
+Naman Dhir | R A OB
+Axar Patel | L A SLA
Shahbaz Ahmed | L A SLA
+Arshdeep Singh | L P LMF
+Mohammed Siraj | R P RF
Gurnoor Brar | L P RF
Prince Yadav | R P RF
+Varun Chakaravarthy | R S MR
Jasprit Bumrah | R P RF

# aus | Australia | AUS | Green and gold | 00573F | 00573F | FFCD00
+Mitchell Marsh | R Bc RM
+Jake Fraser-McGurk | R B -
+Sam Harper | R W -
Lachlan Shaw | R B -
+Tim David | R B OB
+Mitch Owen | R A RM
+Jack Edwards | R A RM
+Nikhil Chaudhary | R A LB
Joel Davies | L S SLA
+Ben Dwarshuis | L P LFM
+Xavier Bartlett | R P RFM
+Spencer Johnson | L P LF
Riley Meredith | R P RF
Mahli Beardman | R P RFM
?Henry Thornton | R P RF
+Adam Zampa | R S LB

# eng | England | ENG | Navy and red | 1B2A5C | 1B2A5C | CE1126
+Phil Salt | R W -
+Tom Banton | R B OB
+Jacob Bethell | L A SLA
+Harry Brook | R Bc RM
+Jordan Cox | R B -
+Will Jacks | R A OB
Aneurin Donald | R B OB
Thomas Rew | R W -
James Coles | R A SLA
+Sam Curran | L A LMF
+Liam Dawson | R A SLA
+Jamie Overton | R A RF
+Adil Rashid | R S LB
+Luke Wood | L P LFM
Eddie Jack | L P RFM
Henry Crocombe | R P RFM

# nz | New Zealand | NZ | Black and beige | 1A1A1E | 1A1A1E | C9B48A
+Finn Allen | R B -
+Tim Seifert | R W -
Devon Conway | L W -
+Mark Chapman | L A SLA
+Glenn Phillips | R A OB
+Daryl Mitchell | R A RM
Bevon Jacobs | R B -
+Michael Bracewell | L A OB
+Mitchell Santner | L Ac SLA
Nathan Smith | R A RMF
Zak Foulkes | R A RM
+Kyle Jamieson | R P RFM
+Matt Henry | R P RFM
+Lockie Ferguson | R P RF
Adam Milne | R P RF
+Jacob Duffy | R P RFM

# sl | Sri Lanka | SL | Bright blue and yellow | 1545B8 | 1545B8 | F5C518
+Kamil Mishara | L B OB
+Kusal Mendis | R Wc -
+Sineth Jayawardena | L B OB
Pathum Nissanka | R B -
Lahiru Udara | R W -
+Kamindu Mendis | L A SLA
Sahan Arachchige | L A OB
+Dasun Shanaka | R A RM
+Chamindu Wickramasinghe | L A RMF
+Dunith Wellalage | L A SLA
+Maheesh Theekshana | R S MO
Vijayakanth Viyaskanth | R S LB
+Dushmantha Chameera | R P RF
Binura Fernando | R P LMF
+Nuwan Thushara | R P RMF
+Eshan Malinga | R P RFM

# pak | Pakistan | PAK | Green | 0B6B3A | 0B6B3A | 9ACD32
+Sahibzada Farhan | R Bc -
+Saim Ayub | L B OB
+Fakhar Zaman | L B SLA
+Hasan Nawaz | R B -
+Abdul Samad | R B -
+?Khawaja Nafay | R W -
?Maaz Sadaqat | L A SLA
+Shadab Khan | R A LB
?Arafat Minhas | L A SLA
+Naseem Shah | R P RF
+Salman Mirza | R P LF
+Sufiyan Moqim | L S LW
+Abrar Ahmed | R S MR
?Muhammad Imran Randhawa | R P RFM
?Razaullah | R P RFM
Shaheen Afridi | L P LF

# wi | West Indies | WI | Maroon and yellow | 7B1E3A | 7B1E3A | F2C230
+Shai Hope | R Wc -
+Jewel Andrew | R B -
+Shimron Hetmyer | L B -
+Roston Chase | R A OB
+Sherfane Rutherford | L B RFM
+Rovman Powell | R B RMF
?Kamil Pooran | R B -
?Quentin Sampson | R B -
+Romario Shepherd | R A RFM
?Keemo Paul | R A RFM
Jason Holder | R A RMF
Shamar Springer | R A RFM
+Matthew Forde | R P RM
+Akeal Hosein | L S SLA
+Gudakesh Motie | L S SLA
+Shamar Joseph | L P RF

# ban | Bangladesh | BAN | Green and red | 006A4E | 006A4E | E0313B
+Tanzid Hasan | L B -
+?Parvez Hossain Emon | L B -
+Litton Das | R Wc OB
+Najmul Hossain Shanto | L B OB
Saif Hassan | R B OB
+Towhid Hridoy | R B OB
+Shamim Hossain | L A OB
?Ariful Islam | R B -
+Mahedi Hasan | R A OB
+Rishad Hossain | R S LB
+Nasum Ahmed | L S SLA
+Taskin Ahmed | L P RF
+Mustafizur Rahman | L P LFM
Khaled Ahmed | R P RM
?Ripon Mondol | R P RFM
Shoriful Islam | L P LFM

# afg | Afghanistan | AFG | Blue and red | 1558C0 | 1558C0 | D32011
+Rahmanullah Gurbaz | R W -
+Ibrahim Zadran | R Bc RMF
+Sediqullah Atal | L B -
?Darwish Rasooli | R B -
?Noor Rahman | R W -
+Azmatullah Omarzai | R A RMF
+Gulbadin Naib | R A RMF
+Mohammad Nabi | R A OB
+Rashid Khan | R S LB
Nangyal Kharoti | L A SLA
+Noor Ahmad | R S LW
+Mujeeb Ur Rahman | R S MO
Allah Ghazanfar | R S MO
+Fazalhaq Farooqi | R P LFM
+Naveen-ul-Haq | R P RMF
?Abdullah Ahmadzai | R P RFM

# ire | Ireland | IRE | Green and orange | 1FA35B | 1B2A49 | FF8A1F
+Ross Adair | R B SLA
Paul Stirling | R B OB
+Tim Tector | R B OB
+Harry Tector | R B OB
+Lorcan Tucker | R Wc -
+Ben Calitz | L B OB
Stephen Doheny | R W OB
+George Dockrell | R A SLA
+Gareth Delany | R A LB
Gavin Hoey | R S LB
Mark Adair | R P RFM
+Matthew Humphreys | R S SLA
+Liam McCarthy | L P RMF
Matthew Hollard | R P RMF
+Jai Moondra | L P RFM
+Reuben Wilson | R P RM

# zim | Zimbabwe | ZIM | Red and yellow | D2232A | D2232A | FFD200
+Brian Bennett | R B OB
+Tadiwanashe Marumani | L W OB
+Ben Curran | L B OB
+Dion Myers | R B RFM
+Sikandar Raza | R Ac OB
+Ryan Burl | L A LB
+Wessly Madhevere | R A OB
Innocent Kaia | R B LB
Tafadzwa Tsiga | R W -
+Brad Evans | R P RF
+Wellington Masakadza | L S SLA
?Graeme Cremer | R S LB
+Blessing Muzarabani | R P RFM
+Newman Nyamhuri | R P LFM
?Kundai Matigimu | R P RFM
Richard Ngarava | L P LFM

# sa | South Africa | SA | Green and yellow | 00703C | 00703C | FFC72C
+Jordan Hermann | L B -
+Matthew Breetzke | R B -
+Connor Esterhuizen | R W -
+Dewald Brevis | R B LB
+Tristan Stubbs | R B OB
Sinethemba Qeshile | R W -
+Donovan Ferreira | R A OB
+Dian Forrester | R A RF
+Tiaan van Vuuren | L A LMF
Corbin Bosch | R A RFM
+Bjorn Fortuin | R Sc SLA
Keshav Maharaj | R S SLA
Prenelan Subrayen | R S OB
+Nqabayomzi Peter | R S LB
+Nqobani Mokoena | R P RFM
JJ Basson | L P LF
";
}
