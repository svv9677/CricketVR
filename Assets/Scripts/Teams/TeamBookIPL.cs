/// The IPL sides for 2027, after the December 2026 auction. How a line reads: TeamBook.
public static partial class TeamBook
{
    private const string IPL = @"
# csk | Chennai Super Kings | CSK | Yellow | FDB913 | FDB913 | 1D4ED8
+Sanju Samson | R W -
+Ruturaj Gaikwad | R Bc OB
+Ayush Mhatre | R B OB
Urvil Patel | R W -
+^Dewald Brevis | R B LB
+Shivam Dube | L A RM
+Sarfaraz Khan | R B LB
Kartik Sharma | R W -
+^Jamie Overton | R A RF
+Prashant Veer | L A SLA
^Nathan Smith | R A RMF
^Akeal Hosein | L S SLA
+^Noor Ahmad | R S LW
+Anshul Kamboj | R P RMF
+Avesh Khan | R P RFM
Tushar Deshpande | L P RFM

# dc | Delhi Capitals | DC | Blue and red | 17449B | 17449B | D71921
+KL Rahul | R Wc -
+?Prithvi Shaw | R B -
+Rishabh Pant | L W -
+^Tristan Stubbs | R B OB
+^David Miller | L B OB
?Sameer Rizvi | R B -
+Axar Patel | L A SLA
+?Ashutosh Sharma | R B RM
+Vipraj Nigam | R A LB
Madhav Tiwari | R A RMF
+^Kyle Jamieson | R P RFM
+^Lungi Ngidi | R P RFM
+Mukesh Kumar | R P RM
?Auqib Nabi | R P RM
?Zeeshan Ansari | R S LB
?Jaydev Unadkat | R P LM

# gt | Gujarat Titans | GT | Navy and gold | 1B2133 | 1B2133 | C9A24B
+Shubman Gill | R Bc OB
+Sai Sudharsan | L B LB
+^Jos Buttler | R W -
+^Glenn Phillips | R A OB
+Washington Sundar | L A OB
+Rahul Tewatia | L A LB
^Tom Banton | R B OB
^Jason Holder | R A RMF
+^Rashid Khan | R S LB
+Sai Kishore | L S SLA
+^Kagiso Rabada | L P RF
+Mohammed Siraj | R P RF
+Prasidh Krishna | R P RFM
Harshal Patel | R P RM
^Anrich Nortje | R P RF
Arshad Khan | L A LM

# pbks | Punjab Kings | PBKS | Red | D71920 | D71920 | E0B040
+Priyansh Arya | L B OB
+Prabhsimran Singh | R W -
+Shreyas Iyer | R Bc LB
+^Cooper Connolly | L A SLA
+^Marcus Stoinis | R A RM
+Shashank Singh | R A RM
+Hardik Pandya | R A RMF
^Azmatullah Omarzai | R A RMF
+Harpreet Brar | L A SLA
^Ben Dwarshuis | L P LFM
^Xavier Bartlett | R P RFM
+^?Trent Boult | R P LFM
+Yuzvendra Chahal | R S LB
+Akash Deep | R P RFM
Vyshak Vijaykumar | R P RM
Musheer Khan | R A SLA

# rr | Rajasthan Royals | RR | Pink and blue | EA1A85 | 1F3C88 | 1F3C88
+Yashasvi Jaiswal | L B LB
+Vaibhav Sooryavanshi | L B SLA
^Lhuan-dre Pretorius | L W -
+Riyan Parag | R Ac LB
+Dhruv Jurel | R W -
+^Donovan Ferreira | R A OB
+Ravindra Jadeja | L A SLA
^Dasun Shanaka | R A RM
+Shubham Dubey | L B OB
+^Jofra Archer | R P RF
+Ravi Bishnoi | R S LB
+^Nandre Burger | L P LFM
+Mohammed Shami | R P RF
Sandeep Sharma | R P RMF
^Nahid Rana | R P RF
Manimaran Siddharth | R S SLA

# rcb | Royal Challengers Bengaluru | RCB | Red and black | C8102E | 1A1A1E | 1A1A1E
+^Phil Salt | R W -
+Virat Kohli | R B RM
+Devdutt Padikkal | L B OB
+Rajat Patidar | R Bc OB
+Jitesh Sharma | R W -
+^Tim David | R B OB
+Krunal Pandya | L A SLA
+^Romario Shepherd | R A RFM
Venkatesh Iyer | L A RM
^Jordan Cox | R W -
+Bhuvneshwar Kumar | R P RM
+^Josh Hazlewood | L P RFM
Yash Dayal | R P LFM
+Suyash Sharma | R S LB
^Jacob Duffy | R P RFM
Rasikh Salam | R P RFM

# kkr | Kolkata Knight Riders | KKR | Purple and gold | 4A2A7B | 4A2A7B | D4AF37
+^Finn Allen | R W -
+^Sunil Narine | L A MO
+Angkrish Raghuvanshi | R B SLA
+^Ben Stokes | L Ac RFM
+^Cameron Green | R A RFM
+Rinku Singh | L B OB
^Rovman Powell | R B RMF
+Ramandeep Singh | R A RM
^Tim Seifert | R W -
Nehal Wadhera | L B LB
+Anukul Roy | L A SLA
+Harshit Rana | R P RF
+Varun Chakaravarthy | R S MR
+Vaibhav Arora | R P RFM
Kartik Tyagi | R P RF
^Shamar Joseph | L P RF

# srh | Sunrisers Hyderabad | SRH | Orange and black | F26522 | 1A1A1E | 1A1A1E
+Abhishek Sharma | L A SLA
+Ishan Kishan | L W -
+^Heinrich Klaasen | R B OB
+^Rachin Ravindra | L A SLA
+Nitish Kumar Reddy | R A RMF
+Aniket Verma | R B RMF
^Shimron Hetmyer | L B -
Salil Arora | R W -
+Harsh Dubey | L A SLA
+^Pat Cummins | R Pc RF
^Brydon Carse | R A RF
Shivang Kumar | R A LW
+^Nathan Ellis | R P RFM
^Eshan Malinga | R P RFM
+T Natarajan | R P LM
+Khaleel Ahmed | R P LFM

# lsg | Lucknow Super Giants | LSG | Dark blue and orange | 14286B | 14286B | F28B00
+^Aiden Markram | R B OB
^Josh Inglis | R W -
+^Nicholas Pooran | L Wc OB
+Ayush Badoni | R A OB
+Abdul Samad | R B LB
+Mukul Choudhary | R W -
+^Sam Curran | L A LMF
+Shahbaz Ahmed | L A SLA
+Deepak Chahar | R P RM
+Kuldeep Yadav | L S LW
^Dushmantha Chameera | R P RF
+Mohsin Khan | L P LMF
Digvesh Rathi | R S LB
+Mayank Yadav | R P RF
Prince Yadav | R P RF
^Spencer Johnson | L P LF

# mi | Mumbai Indians | MI | Blue and gold | 0A4FB0 | 0A4FB0 | D1AB3E
+Rohit Sharma | R Bc OB
+^Quinton de Kock | L W -
^Ryan Rickelton | L W -
+Suryakumar Yadav | R B OB
+Tilak Varma | L B OB
+^Will Jacks | R A OB
+Naman Dhir | R A OB
^Sherfane Rutherford | L B RFM
+^Mitchell Santner | L A SLA
+Shardul Thakur | R A RMF
^Corbin Bosch | R A RFM
+Jasprit Bumrah | R P RF
+Arshdeep Singh | L P LMF
+^Matheesha Pathirana | R P RF
Ashwani Kumar | L P LM
Raghu Sharma | R S LB
";
}
