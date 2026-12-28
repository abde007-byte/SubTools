namespace SubTools;
public static class CollisionFixer
{
    struct CDialogueData
    {
        public int _id,_group,_start,_end,_extra_int;
        public string _textLines,_extra_string;
    }

    //collision fixer: reform dialogues in a way that emulates reverse collision.
    public static int CollisionFix( SubFile sf, bool reverse, string topStyles, int scaleDownEffects, int lineSize )
    {
        int collisions = 0;
        var newDialogues = new List<DialogueData>( sf._dialogues.Count );
        //var DialoguesIndices = SubFile.GetDialoguesIndicesInGroups( sf._dialogues );
        bool addScaleEffects = scaleDownEffects > 0;
        HashSet<string> topStylesHash = new( topStyles.Split(',') );

        //collect dialogues based on style and alignment:
        // applying and reseting group values!
        // wich will bring the problem of what to do with "StyleOverrideCode",
        // mainly codes similar to "\i1",
        // will need a function that detects them then adds their closing counterparts.
        // detecting the alignment from "StyleOverrideCode" then applying it to the entries.
        //var newTopDialogues = new List<DialogueData>();
        //var newDownDialogues = new List<DialogueData>();
        
        

        //initialize empty list
        var DialoguesStylesCount = Restyler.GetStyleListCount();
        var DialoguesIndicesInStylesAndAlignments = new List<int>[ DialoguesStylesCount, 10 ];
        bool[] isTopStyle = new bool[ DialoguesStylesCount ]; //top styles lookup table
        for( int st = 0; st<DialoguesStylesCount; st++ )
        {
            for (int al = 0; al < 10; al++)
            {
                DialoguesIndicesInStylesAndAlignments[st, al ] = [];
            }
            isTopStyle[st] = topStylesHash.Contains( Restyler.GetSSADialogueStyle( st ) );
        }

        //group to alignment lookup table
        int[] groupToAlignment = new int[ Restyler.GetGroupsListCount() ];
        for (int i = 0; i < groupToAlignment.Length; i++)
        {
            var groupParams = Restyler.GetGroupParams( i );
            groupToAlignment[ i ] = FindAlignment( groupParams.StyleOverrideCode );
            //example group "1" have "\an8" in StyleOverrideCode so it returns "8"
        }

        //fill the lists
        for( int i = 0; i < sf._dialogues.Count; i++ )
        {
            DialogueData dialogue = sf._dialogues[i];
            if ( dialogue._group == SubFile.DefaultGroupValueForNoneDialogue)
            {
                //add the NoneGroups
                newDialogues.Add( dialogue );
                continue;
            }
            var downG = Restyler.GroupSSADialogueStyleDowngrade( dialogue._group );
            var groupParams = Restyler.GetGroupParams( downG );
            if ( ! groupParams.IsDialogue )
            {
                //add the NoneDialogues
                newDialogues.Add( dialogue );
                continue;
            }

            var downS = Restyler.SSADialogueStyleDowngrade( dialogue._group );
            var alignment = groupToAlignment[downG];

            //add dialogues grouped by style and alignment
            DialoguesIndicesInStylesAndAlignments[ downS, alignment ].Add( i );
        }

        //merge colliding entries
        for( int st = 0; st < DialoguesStylesCount; st++ )
        {
            for (int al = 0; al < 10; al++ )
            {
                var indicesList = DialoguesIndicesInStylesAndAlignments[st, al ];
                //check if this group's style is in top positioned styles
                bool flipLinePositions = ! isTopStyle[st];
                //check if this group is in top positioned alignments
                flipLinePositions &= ! (al == 7 || al == 8 || al == 9 );
                //xor reverse
                flipLinePositions ^= reverse;

                //lopp through indices list
                int x = 0;
                while ( x < indicesList.Count )
                {
                    //part 1:
                    //create a cluster of colliding dialogues

                    var aDialogue = sf._dialogues[ indicesList[x] ];
                    aDialogue._textLines = ApplyForcedLineBreaks( aDialogue._textLines, lineSize );
                    x++;//move to next
                    int id = 0;
                    var cluster = new List<CDialogueData> { new(){
                        _id = id,
                        _group=aDialogue._group,
                        _start=aDialogue._start,
                        _end=aDialogue._end,
                        _textLines=aDialogue._textLines,
                        _extra_string=aDialogue._extra_string,
                        _extra_int=aDialogue._extra_int
                    } };
                    int clusterEnd = aDialogue._end;
                    //start from next
                    while ( x < indicesList.Count)
                    {
                        var nextDialogue = sf._dialogues[ indicesList[x] ];
                        if ( nextDialogue._start < clusterEnd )
                        {
                            id++;
                            cluster.Add( new(){
                                _id = id,
                                _group=nextDialogue._group,
                                _start=nextDialogue._start,
                                _end=nextDialogue._end,
                                _textLines=ApplyForcedLineBreaks( nextDialogue._textLines, lineSize ),
                                _extra_string=nextDialogue._extra_string,
                                _extra_int=nextDialogue._extra_int
                            } );
                            clusterEnd = Math.Max( clusterEnd, nextDialogue._end);
                            //current x is added to cluster, move to next index
                            x++;
                            collisions++;
                        }
                        else
                        {
                            //continue to process current x index in the next loop
                            break;
                        }
                    }

                    if( cluster.Count == 1)
                    {
                        //part 2:
                        //add the no collision dialogue
                        newDialogues.Add( aDialogue );
                    }
                    else
                    {
                        //part 3:
                        //process the cluster of colliding dialogues

                        //create a list of Boundary times, as keyframes
                        var timeKeyFrames = cluster
                            .SelectMany(d => new[] { d._start, d._end })
                            .OrderBy(x => x)
                            .Distinct()
                            .ToList();
                        
                        //"position fix": create list to record lowest scale seen so far for each CDialogueData
                        int[] clusterDialoguesHighestIndex = [];
                        clusterDialoguesHighestIndex = new int[ cluster.Count ];
                        //for (int i = 0; i < clusterDialoguesHighestIndex.Length; i++) clusterDialoguesHighestIndex[i] = 0;
                        
                        //loop through times keyframes
                        for (int i = 0; i < timeKeyFrames.Count - 1; i++)
                        {
                            int start = timeKeyFrames[i];
                            int end = timeKeyFrames[i + 1];

                            if (start >= end)
                                continue;

                            //select all Dialogues in the cluster within the start/end keyframes
                            var active = cluster
                                .Where(d => d._start <= start && d._end >= end)
                                .ToList();
                            
                            var activeLastIndex = active.Count - 1;
                            if (activeLastIndex == -1)
                                continue;
                            
                            var mainDialogue = active[activeLastIndex];
                            int previousDialogueHighestIndex = 0;
                            var ordered = active.Select( (d, index) =>
                            {
                                //update "position fix" parameters
                                var dialogueIndex = activeLastIndex - index;//reverse index order
                                var dialogueHighestIndex = clusterDialoguesHighestIndex[d._id];
                                if( dialogueIndex > dialogueHighestIndex )
                                {
                                        clusterDialoguesHighestIndex[d._id] = dialogueIndex;
                                        dialogueHighestIndex = dialogueIndex;
                                }

                                (string SOC_open, string SOC_close) = ResolveStyleOverrideCode( d._group, al );
                                string result = SOC_open + d._textLines + SOC_close;
                                if( addScaleEffects )
                                {
                                    //calculate scale; latest entry scale = 100%
                                    int scalePercent = Math.Max(0, 100 - ( dialogueHighestIndex * scaleDownEffects ) );
                                    result = $"{{\\fscx{scalePercent}\\fscy{scalePercent}}}{result}";
                                }
                                
                                //add previous empty lines
                                for( int emptyIndex = dialogueHighestIndex + 1; emptyIndex < previousDialogueHighestIndex; emptyIndex++ )
                                {
                                    string emptyLine = "\u200B";
                                    if(addScaleEffects)
                                    {
                                        int scalePercent = Math.Max(0, 100 - ( emptyIndex * scaleDownEffects ) );
                                        emptyLine = $"{{\\fscx{scalePercent}\\fscy{scalePercent}}}{emptyLine}";
                                    }
                                    if ( flipLinePositions )
                                        result += "\n" + emptyLine;
                                    else
                                        result = emptyLine + "\n" + result;
                                }

                                previousDialogueHighestIndex = dialogueHighestIndex;
                                return result;
                            });

                            // if later dialogue should appear on top of earlier dialogue
                            if ( flipLinePositions ) ordered = ordered.Reverse();
                            //overlap segment: merge all active dialogues textLines
                            string mergedText = string.Join("\n", ordered );
                            
                            //add next empty lines
                            if( previousDialogueHighestIndex > 0 )
                            {
                                for( int emptyIndex = previousDialogueHighestIndex - 1; emptyIndex >= 0; emptyIndex-- )
                                {
                                    string emptyLine = "\u200B";
                                    if( addScaleEffects )
                                    {
                                        var scalePercent = Math.Max(0, 100 - ( emptyIndex * scaleDownEffects ) );
                                        emptyLine = $"{{\\fscx{scalePercent}\\fscy{scalePercent}}}{emptyLine}";
                                    }
                                    if( flipLinePositions )
                                        mergedText = emptyLine + "\n" + mergedText ;
                                    else
                                        mergedText += "\n" + emptyLine ;
                                }
                            }
                            
                            newDialogues.Add(new DialogueData(
                                SubFile.DefaultGroupValueForNoneDialogue,//reset to none group (doesn't really matter)
                                start,
                                end,
                                al!=0? "{\\an"+al.ToString()+"}\n"+mergedText : mergedText, //add alignment
                                aDialogue._style,
                                mainDialogue._extra_string,
                                mainDialogue._extra_int
                            ));
                        }
                    }
                }
            }
        }

        //replace and sort the final list
        sf._dialogues = newDialogues;
        sf.SortByStartTime();
        return collisions;
    }

    private static string ApplyForcedLineBreaks( string input, int lineSize, bool looseLineSize = true )
    {
        if ( string.IsNullOrEmpty( input ) || lineSize <= 0 || input.Contains('\n') )
            return input;

        if ( input.Length <= lineSize )
            return input;

        int parts = (int)Math.Ceiling( (double)input.Length / lineSize );
        int approxLineSize = (int)Math.Ceiling( (double)input.Length / parts );

        var textLines = new List<string>( parts );
        int start = 0;

        while ( start < input.Length )
        {
            // If no whitespace was found, use the chunk boundary
            int breakIndex = input.Length;

            //set Lines count equal calculated parts
            if( looseLineSize && textLines.Count+1 == parts )
            {
                textLines.Add( input.Substring( start, input.Length - start ) );
                break;
            }

            int end = start + approxLineSize;
            if ( end < input.Length )
            {
                // Try forward first
                var limit = Math.Min(start + lineSize, input.Length-1 );
                for ( int i = end; i <= limit; i++ )
                {
                    if ( char.IsWhiteSpace( input[i] ) )
                    {
                        breakIndex = i;
                        break;
                    }
                }
                // If the chunk is still too large, fall back to reverse scan
                if ( breakIndex > limit )
                {
                    for ( int i = end - 1; i > start; i-- )
                    {
                        if ( char.IsWhiteSpace( input[i] ) )
                        {
                            breakIndex = i;
                            break;
                        }
                    }
                }
            }

            // Use the exact slice up to the break
            textLines.Add( input.Substring( start, breakIndex - start ) );

            //set the new start pos
            start = breakIndex+1;
            //remove any additional whitespaces
            while ( start < input.Length && char.IsWhiteSpace( input[start] ) )
                start++;
        }

        return string.Join( "\\N", textLines );//using \N will add to the styling!
    }
    private static int FindAlignment(string text)
    {
        if (text is null)
            return 0;

        int index = text.IndexOf("\\an", StringComparison.OrdinalIgnoreCase);
        if (index >= 0 && index + 3 < text.Length)
        {
            char digit = text[index + 3];
            if (digit >= '0' && digit <= '9')
                return digit - '0';
        }
        return 0;
    }
    private static (string SOC_open, string SOC_close) ResolveStyleOverrideCode( int group, int alignment )
    {
        var downG = Restyler.GroupSSADialogueStyleDowngrade( group );
        var groupParams = Restyler.GetGroupParams( downG );
        
        //remove alignment code
        string SOC = groupParams.StyleOverrideCode.Replace( "\\an"+alignment.ToString(), "" );

        //set closing tags
        var SOC_close = new System.Text.StringBuilder( "{", 14 );
        foreach (char styleTag in new[] { 'b', 'i', 'u', 's' })
        {
            if (SOC.Contains($"\\{styleTag}1", StringComparison.OrdinalIgnoreCase))
                SOC_close.Append('\\').Append(styleTag).Append('0');
        }
        SOC_close.Append('}');

        return (SOC, SOC_close.Length==2?"":SOC_close.ToString());
    }

    public static void CollisionFix( bool reverse, string topStyles, int scaleDownEffects, int lineSize )
    {
        if( FileLoader.SubFiles.Count == 0)
        {
            ConsoleHelper.Warning("need to load files!");
            return;
        }

        /*
        private static string[] _ScalePercent = [];
        private static int _ScalePercentHigh;
        //create ScalePercent lookup data
        if( scaleDownEffects > 0)
        {
            _ScalePercentHigh = (int)Math.Ceiling( (double)100.0 / scaleDownEffects);
            _ScalePercent = new string[_ScalePercentHigh+1];
            int scalePercent = 100;
            for (int i = 0; i < _ScalePercentHigh; i++)
            {
                _ScalePercent[i] = $"{{\\fscx{scalePercent}\\fscy{scalePercent}}}";
                scalePercent -= scaleDownEffects;
            }
            _ScalePercent[_ScalePercentHigh] = "{\\fscx0\\fscy0}";
        }
        else
        {
            _ScalePercent = [""];
            _ScalePercentHigh = 0;
        }
        */

        int totalFiles = 0;
        int totalCollisions = 0;
        for( int i=0; i<FileLoader.SubFiles.Count; i++ )
        {
            SubFile subFile = FileLoader.SubFiles[i];
            //CollisionFix
            ConsoleHelper.Verbose($"{subFile.FilePath}", "Collision fixing: ");
            var collisions = CollisionFix( subFile, reverse, topStyles, scaleDownEffects, lineSize );
            
            ConsoleHelper.Verbose($"\t\tcollisions detected: {collisions}", "");
            totalFiles++;
            totalCollisions += collisions;
        }

        ConsoleHelper.Success($"Files processed: {totalFiles} | Total collisions detected: {totalCollisions}", "Completed. ");
    }
}
