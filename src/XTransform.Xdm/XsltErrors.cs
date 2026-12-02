namespace XTransform.Xdm;

/// <summary>
/// W3C XSLT 2.0 error codes.
/// All codes share the namespace http://www.w3.org/2005/xqt-errors (prefix "err").
/// Add new codes here as later tasks need them.
/// </summary>
public static class XsltErrors
{
    /// <summary>It is a static error if the stylesheet contains a construct that is not permitted at that point. (XSLT 2.0 §2.5)</summary>
    public static readonly QName XTSE0010 = new QName("err", XPathErrors.Namespace, "XTSE0010");

    /// <summary>It is a static error if an attribute value does not match the type the XSLT specification requires for it (for example a yes/no attribute). (XSLT 2.0 §3.5)</summary>
    public static readonly QName XTSE0020 = new QName("err", XPathErrors.Namespace, "XTSE0020");

    /// <summary>It is a static error if two xsl:output declarations with the same name and import precedence specify different values for the same attribute. (XSLT 2.0 §20)</summary>
    public static readonly QName XTSE1560 = new QName("err", XPathErrors.Namespace, "XTSE1560");

    /// <summary>It is a static error if a basic (non-schema-aware) processor encounters xsl:import-schema. (XSLT 2.0 §3.12)</summary>
    public static readonly QName XTSE1650 = new QName("err", XPathErrors.Namespace, "XTSE1650");

    /// <summary>It is a static error if a basic (non-schema-aware) processor encounters a type attribute, or a validation or default-validation attribute other than strip. (XSLT 2.0 §3.12)</summary>
    public static readonly QName XTSE1660 = new QName("err", XPathErrors.Namespace, "XTSE1660");

    /// <summary>Serialization error: the requested output encoding is not supported. (Serialization 1.0 §3)</summary>
    public static readonly QName SESU0007 = new QName("err", XPathErrors.Namespace, "SESU0007");

    /// <summary>Serialization error: standalone or doctype-system is specified and the result has more than one element, or any text, child of its document node. (Serialization 2.0 §5.1)</summary>
    public static readonly QName SEPM0004 = new QName("err", XPathErrors.Namespace, "SEPM0004");

    /// <summary>Serialization error: omit-xml-declaration is yes while standalone is given, or the version is not 1.0 and doctype-system is given. (Serialization 2.0 §5.1)</summary>
    public static readonly QName SEPM0009 = new QName("err", XPathErrors.Namespace, "SEPM0009");

    /// <summary>Serialization error: undeclare-prefixes is yes with XML 1.0. (Serialization 3.0 §5.1)</summary>
    public static readonly QName SEPM0010 = new QName("err", XPathErrors.Namespace, "SEPM0010");

    /// <summary>Serialization error: a serialization parameter has an invalid value, such as a doctype-public that is not a public identifier. (Serialization 2.0 §3)</summary>
    public static readonly QName SEPM0016 = new QName("err", XPathErrors.Namespace, "SEPM0016");

    /// <summary>Serialization error: XML 1.0 output holds a character that XML 1.0 does not allow, such as a control character from an XML 1.1 document. (Serialization 2.0 §7.1)</summary>
    public static readonly QName SERE0006 = new QName("err", XPathErrors.Namespace, "SERE0006");

    /// <summary>Serialization error: the html method was asked to serialize a character in the range #x7F-#x9F. (Serialization 2.0 §7.1)</summary>
    public static readonly QName SERE0014 = new QName("err", XPathErrors.Namespace, "SERE0014");

    /// <summary>Serialization error: a processing instruction contains <c>&gt;</c> and the html method cannot represent it. (Serialization 2.0 §7.1)</summary>
    public static readonly QName SERE0015 = new QName("err", XPathErrors.Namespace, "SERE0015");

    /// <summary>Serialization error: the requested normalization form is not supported. (Serialization 2.0 §4)</summary>
    public static readonly QName SESU0011 = new QName("err", XPathErrors.Namespace, "SESU0011");

    /// <summary>Serialization error: the requested version of the output method is not supported. (Serialization 2.0 §7)</summary>
    public static readonly QName SESU0013 = new QName("err", XPathErrors.Namespace, "SESU0013");

    /// <summary>It is a static error if the value of the version attribute on xsl:stylesheet is not a valid xs:decimal. (XSLT 2.0 §3.6)</summary>
    public static readonly QName XTSE0110 = new QName("err", XPathErrors.Namespace, "XTSE0110");

    /// <summary>It is a static error if the xsl:stylesheet or xsl:transform element has text content other than whitespace. (XSLT 2.0 §3.6)</summary>
    public static readonly QName XTSE0120 = new QName("err", XPathErrors.Namespace, "XTSE0120");

    /// <summary>It is a static error if an xsl:include element is not a top-level element. (XSLT 2.0 §3.10.1)</summary>
    public static readonly QName XTSE0170 = new QName("err", XPathErrors.Namespace, "XTSE0170");

    /// <summary>It is a static error if a stylesheet module directly or indirectly includes itself. (XSLT 2.0 §3.11.1)</summary>
    public static readonly QName XTSE0180 = new QName("err", XPathErrors.Namespace, "XTSE0180");

    /// <summary>It is a static error if a child element of xsl:stylesheet/xsl:transform is in a null namespace. (XSLT 2.0 §3.6)</summary>
    public static readonly QName XTSE0130 = new QName("err", XPathErrors.Namespace, "XTSE0130");

    /// <summary>A forwards-compatible processing warning: unknown construct accepted but ignored. (XSLT 2.0 §3.7)</summary>
    public static readonly QName XTSE0150 = new QName("err", XPathErrors.Namespace, "XTSE0150");

    /// <summary>It is a static error if a stylesheet module referenced by xsl:include or xsl:import cannot be retrieved or is not a valid stylesheet module. (XSLT 2.0 §3.11)</summary>
    public static readonly QName XTSE0165 = new QName("err", XPathErrors.Namespace, "XTSE0165");

    /// <summary>It is a static error if an xsl:import element is not a top-level element. (XSLT 2.0 §3.10.2)</summary>
    public static readonly QName XTSE0190 = new QName("err", XPathErrors.Namespace, "XTSE0190");

    /// <summary>It is a static error if an xsl:import child does not precede all other element children of xsl:stylesheet, including xsl:include and user-defined data elements. (XSLT 2.0 §3.10.2)</summary>
    public static readonly QName XTSE0200 = new QName("err", XPathErrors.Namespace, "XTSE0200");

    /// <summary>It is a static error if a stylesheet module directly or indirectly includes or imports itself. (XSLT 2.0 §3.11)</summary>
    public static readonly QName XTSE0210 = new QName("err", XPathErrors.Namespace, "XTSE0210");

    /// <summary>It is a static error if a stylesheet contains more than one binding of a global variable with the same name and the same import precedence. (XSLT 2.0 §9.3)</summary>
    public static readonly QName XTSE0630 = new QName("err", XPathErrors.Namespace, "XTSE0630");

    /// <summary>It is a static error if a stylesheet contains more than one template with the same name and the same import precedence. (XSLT 2.0 §6.2)</summary>
    public static readonly QName XTSE0660 = new QName("err", XPathErrors.Namespace, "XTSE0660");

    /// <summary>It is a static error if a stylesheet contains an xsl:apply-templates whose mode attribute refers to a mode that is not used by any template rule. (XSLT 2.0 §6.4)</summary>
    public static readonly QName XTSE0680 = new QName("err", XPathErrors.Namespace, "XTSE0680");

    /// <summary>It is a static error if a name in a use-attribute-sets attribute is not the name of an xsl:attribute-set declared in the stylesheet. (XSLT 2.0 §10.2)</summary>
    public static readonly QName XTSE0710 = new QName("err", XPathErrors.Namespace, "XTSE0710");

    /// <summary>It is a static error if an xsl:attribute-set directly or indirectly references itself through its use-attribute-sets attribute. (XSLT 2.0 §10.2)</summary>
    public static readonly QName XTSE0720 = new QName("err", XPathErrors.Namespace, "XTSE0720");

    /// <summary>It is a static error if the name attribute of an xsl:function element does not have a prefix (functions must live in a namespace). (XSLT 2.0 §10.3)</summary>
    public static readonly QName XTSE0740 = new QName("err", XPathErrors.Namespace, "XTSE0740");

    /// <summary>It is a static error if the pattern contains a construct that is not allowed in a pattern. (XSLT 2.0 §5.5.2)</summary>
    public static readonly QName XTSE0340 = new QName("err", XPathErrors.Namespace, "XTSE0340");

    /// <summary>It is a static error if an attribute value template contains an unmatched left or right curly bracket. (XSLT 2.0 §5.6.1)</summary>
    public static readonly QName XTSE0370 = new QName("err", XPathErrors.Namespace, "XTSE0370");

    /// <summary>It is a static error if an element from the XSLT namespace is used in a context where it is not permitted, or if a required attribute is missing, or if an unknown element is encountered outside forwards-compatible mode. (XSLT 2.0 §3.7)</summary>
    public static readonly QName XTSE0805 = new QName("err", XPathErrors.Namespace, "XTSE0805");

    /// <summary>Recoverable dynamic error: attribute or namespace node emitted after a child node on the same element. (XSLT 2.0 §5.6.3)</summary>
    public static readonly QName XTDE0410 = new QName("err", XPathErrors.Namespace, "XTDE0410");

    /// <summary>Non-recoverable dynamic error: an attribute or namespace node was added to a document node (no open element). (XSLT 2.0 §5.7.1)</summary>
    public static readonly QName XTDE0420 = new QName("err", XPathErrors.Namespace, "XTDE0420");

    /// <summary>Recoverable dynamic error: xsl:comment body contains a two-hyphen sequence or ends with a hyphen. (XSLT 2.0 §11.8)</summary>
    public static readonly QName XTDE0450 = new QName("err", XPathErrors.Namespace, "XTDE0450");

    /// <summary>Recoverable dynamic error: multiple template rules match a node with equal import precedence and priority. (XSLT 2.0 §6.4)</summary>
    public static readonly QName XTRE0540 = new QName("err", XPathErrors.Namespace, "XTRE0540");

    /// <summary>It is a dynamic error if the initial named template does not exist in the stylesheet. (XSLT 2.0 §2.3)</summary>
    public static readonly QName XTDE0040 = new QName("err", XPathErrors.Namespace, "XTDE0040");

    /// <summary>It is a dynamic error if the initial mode is not used by any template rule. (XSLT 2.0 §2.3)</summary>
    public static readonly QName XTDE0045 = new QName("err", XPathErrors.Namespace, "XTDE0045");

    /// <summary>It is a dynamic error if the invocation of the stylesheet specifies both an initial mode and an initial template. (XSLT 2.0 §2.3)</summary>
    public static readonly QName XTDE0047 = new QName("err", XPathErrors.Namespace, "XTDE0047");

    /// <summary>It is a dynamic error if the name of an xsl:element uses the xmlns prefix or the XMLNS namespace. (XSLT 2.0 §11.2, erratum E6)</summary>
    public static readonly QName XTDE0835 = new QName("err", XPathErrors.Namespace, "XTDE0835");

    /// <summary>It is a dynamic error if the name of an xsl:attribute uses the xmlns prefix or the XMLNS namespace. (XSLT 2.0 §11.3.1, erratum E6)</summary>
    public static readonly QName XTDE0865 = new QName("err", XPathErrors.Namespace, "XTDE0865");

    /// <summary>It is a dynamic error if no value is supplied for a required global stylesheet parameter. (XSLT 2.0 §9.5)</summary>
    public static readonly QName XTDE0050 = new QName("err", XPathErrors.Namespace, "XTDE0050");

    /// <summary>It is a dynamic error if a global variable depends on itself. (XSLT 2.0 §9.3)</summary>
    public static readonly QName XTDE0640 = new QName("err", XPathErrors.Namespace, "XTDE0640");
    /// <summary>XTDE1360: fn:current() was called when there is no current item.</summary>
    public static readonly QName XTDE1360 = new QName("err", XPathErrors.Namespace, "XTDE1360");
    /// <summary>XTDE0980: an xsl:number value cannot be converted to a non-negative integer. (XSLT 2.0 §12.1)</summary>
    public static readonly QName XTDE0980 = new QName("err", XPathErrors.Namespace, "XTDE0980");
    /// <summary>XTTE0990: xsl:number has no value or select and the context item is not a node. (XSLT 2.0 §12.2)</summary>
    public static readonly QName XTTE0990 = new QName("err", XPathErrors.Namespace, "XTTE0990");
    /// <summary>XTTE1000: the select of xsl:number is not a single node. (XSLT 2.0 §12.2)</summary>
    public static readonly QName XTTE1000 = new QName("err", XPathErrors.Namespace, "XTTE1000");
    /// <summary>XTSE0975: xsl:number has a value attribute together with select, level, count or from. (XSLT 2.0 §12.1)</summary>
    public static readonly QName XTSE0975 = new QName("err", XPathErrors.Namespace, "XTSE0975");
    /// <summary>XTDE1140: the regex of xsl:analyze-string is not a valid regular expression. (XSLT 2.0 §15.1)</summary>
    public static readonly QName XTDE1140 = new QName("err", XPathErrors.Namespace, "XTDE1140");
    /// <summary>XTDE1145: the flags of xsl:analyze-string are not valid. (XSLT 2.0 §15.1)</summary>
    public static readonly QName XTDE1145 = new QName("err", XPathErrors.Namespace, "XTDE1145");
    /// <summary>XTDE1150: the regex of xsl:analyze-string matches a zero-length string. (XSLT 2.0 §15.1)</summary>
    public static readonly QName XTDE1150 = new QName("err", XPathErrors.Namespace, "XTDE1150");
    /// <summary>XTSE1130: xsl:analyze-string has neither xsl:matching-substring nor xsl:non-matching-substring. (XSLT 2.0 §15.1)</summary>
    public static readonly QName XTSE1130 = new QName("err", XPathErrors.Namespace, "XTSE1130");
    /// <summary>It is a static error if an XSLT element that must be empty has any content other than comments or processing instructions, including whitespace preserved by xml:space. (XSLT 2.0 §3.1)</summary>
    public static readonly QName XTSE0260 = new QName("err", XPathErrors.Namespace, "XTSE0260");

    /// <summary>XTSE0280: a prefixed lexical QName in an attribute (or a name test in xsl:strip-space / xsl:preserve-space) uses a prefix with no namespace declaration in scope. (XSLT 2.0 §5.1.1)</summary>
    public static readonly QName XTSE0280 = new QName("err", XPathErrors.Namespace, "XTSE0280");
    /// <summary>XTRE0270: an element matches conflicting xsl:strip-space and xsl:preserve-space declarations. Recoverable. (XSLT 2.0 §4.4)</summary>
    public static readonly QName XTRE0270 = new QName("err", XPathErrors.Namespace, "XTRE0270");

    /// <summary>XTTE0510: xsl:apply-templates has no select attribute and the context item is not a node. (XSLT 2.0 §6.1)</summary>
    public static readonly QName XTTE0510 = new QName("err", XPathErrors.Namespace, "XTTE0510");

    /// <summary>XTSE0080: a name in a reserved namespace is used for a user-defined component. (XSLT 2.0 §3.5)</summary>
    public static readonly QName XTSE0080 = new QName("err", XPathErrors.Namespace, "XTSE0080");

    /// <summary>XTDE0060: the initial named template has a required non-tunnel parameter, which a processor cannot supply. (XSLT 2.0 §2.3)</summary>
    public static readonly QName XTDE0060 = new QName("err", XPathErrors.Namespace, "XTDE0060");

    /// <summary>XTSE0650: xsl:call-template names a template that does not exist. (XSLT 2.0 §10.1)</summary>
    public static readonly QName XTSE0650 = new QName("err", XPathErrors.Namespace, "XTSE0650");

    /// <summary>XTSE0690: xsl:call-template does not supply a required non-tunnel parameter of the template. (XSLT 2.0 §10.1.1)</summary>
    public static readonly QName XTSE0690 = new QName("err", XPathErrors.Namespace, "XTSE0690");

    /// <summary>XTSE0670: two xsl:with-param elements of one call name the same parameter. (XSLT 2.0 §10.1.1)</summary>
    public static readonly QName XTSE0670 = new QName("err", XPathErrors.Namespace, "XTSE0670");

    /// <summary>XTSE0870: xsl:value-of has both a select attribute and content. (XSLT 2.0 §11.4)</summary>
    public static readonly QName XTSE0870 = new QName("err", XPathErrors.Namespace, "XTSE0870");

    /// <summary>XTSE0760: an xsl:param of an xsl:function has a default value. (XSLT 2.0 §10.3)</summary>
    public static readonly QName XTSE0760 = new QName("err", XPathErrors.Namespace, "XTSE0760");

    /// <summary>It is a static error if an xsl:template has neither a match nor a name attribute, or has a mode or priority attribute without a match attribute. (XSLT 2.0 §6)</summary>
    public static readonly QName XTSE0500 = new QName("err", XPathErrors.Namespace, "XTSE0500");

    /// <summary>XTSE0550: the mode list of an xsl:template is empty, repeats a token, contains an invalid token, or combines #all with another value. (XSLT 2.0 §6.5)</summary>
    public static readonly QName XTSE0550 = new QName("err", XPathErrors.Namespace, "XTSE0550");

    /// <summary>XTSE0580: two parameters of one template or function have the same name. (XSLT 2.0 §9.2)</summary>
    public static readonly QName XTSE0580 = new QName("err", XPathErrors.Namespace, "XTSE0580");

    /// <summary>XTSE0620: a variable-binding element has both a select attribute and content. (XSLT 2.0 §9.3)</summary>
    public static readonly QName XTSE0620 = new QName("err", XPathErrors.Namespace, "XTSE0620");

    /// <summary>XTTE0790: an argument of a stylesheet function cannot be converted to the as type of its parameter. (XSLT 2.0 §10.3)</summary>
    public static readonly QName XTTE0790 = new QName("err", XPathErrors.Namespace, "XTTE0790");

    /// <summary>XTTE0780: the result of a stylesheet function cannot be converted to its as type. (XSLT 2.0 §10.3)</summary>
    public static readonly QName XTTE0780 = new QName("err", XPathErrors.Namespace, "XTTE0780");

    /// <summary>XTTE0505: the result of a template body cannot be converted to the as type of the template. (XSLT 2.0 §6.1)</summary>
    public static readonly QName XTTE0505 = new QName("err", XPathErrors.Namespace, "XTTE0505");

    /// <summary>XTDE0610: a parameter whose as type does not allow the empty sequence, with no default, was not supplied. (XSLT 2.0 §9.2)</summary>
    public static readonly QName XTDE0610 = new QName("err", XPathErrors.Namespace, "XTDE0610");

    /// <summary>XTTE0600: the default value of a parameter cannot be converted to its as type. (XSLT 2.0 §9.2)</summary>
    public static readonly QName XTTE0600 = new QName("err", XPathErrors.Namespace, "XTTE0600");

    /// <summary>XTTE0590: a supplied parameter value cannot be converted to the as type of the parameter. (XSLT 2.0 §9.2)</summary>
    public static readonly QName XTTE0590 = new QName("err", XPathErrors.Namespace, "XTTE0590");

    /// <summary>XTTE0570: the value of a variable cannot be converted to its as type. (XSLT 2.0 §9.1)</summary>
    public static readonly QName XTTE0570 = new QName("err", XPathErrors.Namespace, "XTTE0570");

    /// <summary>XTDE0560: xsl:apply-imports or xsl:next-match is evaluated when there is no current template rule. (XSLT 2.0 §6.7)</summary>
    public static readonly QName XTDE0560 = new QName("err", XPathErrors.Namespace, "XTDE0560");

    /// <summary>XTSE1070: current-grouping-key() is used within a pattern. (XSLT 2.0 §14.2)</summary>
    public static readonly QName XTSE1070 = new QName("err", XPathErrors.Namespace, "XTSE1070");

    /// <summary>XTSE1060: current-group() is used within a pattern. (XSLT 2.0 §14.1)</summary>
    public static readonly QName XTSE1060 = new QName("err", XPathErrors.Namespace, "XTSE1060");

    /// <summary>XTSE1017: the stable attribute of xsl:sort appears on an xsl:sort that is not the first of its siblings. (XSLT 2.0 §13.1)</summary>
    public static readonly QName XTSE1017 = new QName("err", XPathErrors.Namespace, "XTSE1017");

    /// <summary>XTTE1120: group-starting-with or group-ending-with is used and the population contains an item that is not a node. (XSLT 2.0 §14.3)</summary>
    public static readonly QName XTTE1120 = new QName("err", XPathErrors.Namespace, "XTTE1120");

    /// <summary>XTDE1110: the collation of xsl:for-each-group is not supported. (XSLT 2.0 §14.3)</summary>
    public static readonly QName XTDE1110 = new QName("err", XPathErrors.Namespace, "XTDE1110");

    /// <summary>XTTE1100: a group-adjacent key is not exactly one atomic value. (XSLT 2.0 §14.3)</summary>
    public static readonly QName XTTE1100 = new QName("err", XPathErrors.Namespace, "XTTE1100");

    /// <summary>XTSE1090: xsl:for-each-group has a collation attribute without group-by or group-adjacent. (XSLT 2.0 §14.3)</summary>
    public static readonly QName XTSE1090 = new QName("err", XPathErrors.Namespace, "XTSE1090");

    /// <summary>XTSE1080: xsl:for-each-group has none or more than one of group-by, group-adjacent, group-starting-with and group-ending-with. (XSLT 2.0 §14.3)</summary>
    public static readonly QName XTSE1080 = new QName("err", XPathErrors.Namespace, "XTSE1080");

    /// <summary>XTSE1015: xsl:sort has both a select attribute and content. (XSLT 2.0 §13.1)</summary>
    public static readonly QName XTSE1015 = new QName("err", XPathErrors.Namespace, "XTSE1015");

    /// <summary>XTTE1020: a sort key evaluates to a sequence of more than one item. (XSLT 2.0 §13.1.2)</summary>
    public static readonly QName XTTE1020 = new QName("err", XPathErrors.Namespace, "XTTE1020");

    /// <summary>XTDE1035: xsl:sort names a collation that is not supported. (XSLT 2.0 §13.1.3)</summary>
    public static readonly QName XTDE1035 = new QName("err", XPathErrors.Namespace, "XTDE1035");

    /// <summary>XTDE1030: sort keys that cannot be compared with each other. (XSLT 2.0 §13.1.2)</summary>
    public static readonly QName XTDE1030 = new QName("err", XPathErrors.Namespace, "XTDE1030");

    /// <summary>XTDE0030: an attribute value template of xsl:sort (order, data-type, case-order, stable) gives an invalid value. (XSLT 2.0 §13.1.1)</summary>
    public static readonly QName XTDE0030 = new QName("err", XPathErrors.Namespace, "XTDE0030");

    /// <summary>XTDE1350: a date or time picture refers to a component the value does not have, such as a year in a time. (XSLT 2.0 §16.5.1)</summary>
    public static readonly QName XTDE1350 = new QName("err", XPathErrors.Namespace, "XTDE1350");

    /// <summary>XTDE1340: the picture string of format-date, format-time or format-dateTime is invalid (or an unsupported-argument value is malformed). (XSLT 2.0 §16.5.1)</summary>
    public static readonly QName XTDE1340 = new QName("err", XPathErrors.Namespace, "XTDE1340");

    /// <summary>XTSE0090: an element has an attribute that is not allowed on it. (XSLT 2.0 §3.7)</summary>
    public static readonly QName XTSE0090 = new QName("err", XPathErrors.Namespace, "XTSE0090");

    /// <summary>XTDE1310: the picture string of format-number is invalid. (XSLT 2.0 §16.4.2)</summary>
    public static readonly QName XTDE1310 = new QName("err", XPathErrors.Namespace, "XTDE1310");

    /// <summary>XTDE1280: format-number names a decimal format that is not declared (or the name is not a valid QName). (XSLT 2.0 §16.4)</summary>
    public static readonly QName XTDE1280 = new QName("err", XPathErrors.Namespace, "XTDE1280");

    /// <summary>XTSE1300: two picture symbols of a decimal format use the same character. (XSLT 2.0 §16.4.1)</summary>
    public static readonly QName XTSE1300 = new QName("err", XPathErrors.Namespace, "XTSE1300");

    /// <summary>XTSE1295: the zero-digit of a decimal format is not a digit with value zero. (XSLT 2.0 §16.4.1)</summary>
    public static readonly QName XTSE1295 = new QName("err", XPathErrors.Namespace, "XTSE1295");

    /// <summary>XTSE1290: two xsl:decimal-format declarations of one format give different values for a property at the same import precedence. (XSLT 2.0 §16.4.1)</summary>
    public static readonly QName XTSE1290 = new QName("err", XPathErrors.Namespace, "XTSE1290");

    /// <summary>XTDE1390: the argument of system-property has a prefix with no namespace binding. (XSLT 2.0 §16.6.3)</summary>
    public static readonly QName XTDE1390 = new QName("err", XPathErrors.Namespace, "XTDE1390");

    /// <summary>XTDE1460: the format attribute of xsl:result-document names no xsl:output declaration. (XSLT 2.0 §19.1)</summary>
    public static readonly QName XTDE1460 = new QName("err", XPathErrors.Namespace, "XTDE1460");

    /// <summary>XTDE1480: xsl:result-document is evaluated in temporary output state. (XSLT 2.0 §19.1)</summary>
    public static readonly QName XTDE1480 = new QName("err", XPathErrors.Namespace, "XTDE1480");

    /// <summary>XTDE1490: two result trees are written to the same URI. (XSLT 2.0 §19.1)</summary>
    public static readonly QName XTDE1490 = new QName("err", XPathErrors.Namespace, "XTDE1490");

    /// <summary>XTDE1400: the argument of function-available has a prefix with no namespace binding. (XSLT 2.0 §16.6.1)</summary>
    public static readonly QName XTDE1400 = new QName("err", XPathErrors.Namespace, "XTDE1400");

    /// <summary>XTDE1425: the argument of type-available has a prefix with no namespace binding. (XSLT 2.0 §16.6.5)</summary>
    public static readonly QName XTDE1425 = new QName("err", XPathErrors.Namespace, "XTDE1425");

    /// <summary>XTDE1440: the argument of element-available has a prefix with no namespace binding. (XSLT 2.0 §16.6.2)</summary>
    public static readonly QName XTDE1440 = new QName("err", XPathErrors.Namespace, "XTDE1440");

    /// <summary>XTDE1450: an instruction that is not available (an unknown XSLT instruction in forwards-compatible mode, or an extension instruction this processor lacks) was evaluated and has no xsl:fallback. (XSLT 2.0 §3.9, §18.2)</summary>
    public static readonly QName XTDE1450 = new QName("err", XPathErrors.Namespace, "XTDE1450");

    /// <summary>FOUT1170: unparsed-text could not read the resource (not found, bad encoding, invalid characters).</summary>
    public static readonly QName FOUT1170 = new QName("err", XPathErrors.Namespace, "FOUT1170");
    /// <summary>XTDE1270: the third argument of key() is not a single node in a document. (XSLT 2.0 §16.4)</summary>
    public static readonly QName XTDE1270 = new QName("err", XPathErrors.Namespace, "XTDE1270");

    /// <summary>It is a dynamic error if xsl:call-template is invoked without a value for a required xsl:param. (XSLT 2.0 §9.5)</summary>
    public static readonly QName XTDE0700 = new QName("err", XPathErrors.Namespace, "XTDE0700");

    /// <summary>Implementation-defined limit exceeded — recursion depth. (XSLT 2.0 §2.9)</summary>
    public static readonly QName XTDE0810 = new QName("err", XPathErrors.Namespace, "XTDE0810");

    /// <summary>Raised by xsl:message with terminate="yes". (XSLT 2.0 §16)</summary>
    public static readonly QName XTMM9000 = new QName("err", XPathErrors.Namespace, "XTMM9000");

    /// <summary>It is a non-recoverable dynamic error if the effective value of the name attribute of xsl:element is not a lexical QName. (XSLT 2.0 §11.2)</summary>
    public static readonly QName XTDE0820 = new QName("err", XPathErrors.Namespace, "XTDE0820");

    /// <summary>It is a non-recoverable dynamic error if the name of an xsl:element has a prefix that no namespace declaration binds and the instruction has no namespace attribute. (XSLT 2.0 §11.2)</summary>
    public static readonly QName XTDE0830 = new QName("err", XPathErrors.Namespace, "XTDE0830");

    /// <summary>It is a non-recoverable dynamic error if the effective value of the name attribute of xsl:attribute is not a lexical QName. (XSLT 2.0 §11.3.1)</summary>
    public static readonly QName XTDE0850 = new QName("err", XPathErrors.Namespace, "XTDE0850");

    /// <summary>It is a non-recoverable dynamic error if the name of an xsl:attribute is xmlns and there is no namespace attribute. (XSLT 2.0 §11.3.1)</summary>
    public static readonly QName XTDE0855 = new QName("err", XPathErrors.Namespace, "XTDE0855");

    /// <summary>It is a non-recoverable dynamic error if the name of an xsl:attribute has a prefix that no namespace declaration binds and the instruction has no namespace attribute. (XSLT 2.0 §11.3.1)</summary>
    public static readonly QName XTDE0860 = new QName("err", XPathErrors.Namespace, "XTDE0860");

    /// <summary>It is a non-recoverable dynamic error if the name of an xsl:processing-instruction is not an NCName, or is xml in any case. (XSLT 2.0 §11.5)</summary>
    public static readonly QName XTDE0890 = new QName("err", XPathErrors.Namespace, "XTDE0890");

    /// <summary>It is a non-recoverable dynamic error if the name argument of key() is not a lexical QName with a bound prefix, or is not the name of an xsl:key declaration. (XSLT 2.0 §16.3)</summary>
    public static readonly QName XTDE1260 = new QName("err", XPathErrors.Namespace, "XTDE1260");

    /// <summary>It is a type error if the sequence selected by xsl:apply-templates contains an item that is not a node. (XSLT 2.0 §6.1)</summary>
    public static readonly QName XTTE0520 = new QName("err", XPathErrors.Namespace, "XTTE0520");

    /// <summary>It is a static error if an unescaped left curly bracket appears in a fixed part of an attribute value template without a matching right curly bracket. (XSLT 2.0 §5.6.1)</summary>
    public static readonly QName XTSE0350 = new QName("err", XPathErrors.Namespace, "XTSE0350");

    /// <summary>It is a static error if the priority attribute of an xsl:template is not a valid xs:decimal. (XSLT 2.0 §6.4)</summary>
    public static readonly QName XTSE0530 = new QName("err", XPathErrors.Namespace, "XTSE0530");

    /// <summary>It is a static error if two xsl:function declarations have the same expanded name and arity and the same import precedence. (XSLT 2.0 §10.3)</summary>
    public static readonly QName XTSE0770 = new QName("err", XPathErrors.Namespace, "XTSE0770");

    /// <summary>It is a static error if an xsl:attribute has a select attribute and non-empty content. (XSLT 2.0 §11.3.1)</summary>
    public static readonly QName XTSE0840 = new QName("err", XPathErrors.Namespace, "XTSE0840");

    /// <summary>It is a static error if an xsl:processing-instruction has a select attribute and non-empty content. (XSLT 2.0 §11.5)</summary>
    public static readonly QName XTSE0880 = new QName("err", XPathErrors.Namespace, "XTSE0880");

    /// <summary>It is a static error if an xsl:comment has a select attribute and non-empty content. (XSLT 2.0 §11.6)</summary>
    public static readonly QName XTSE0940 = new QName("err", XPathErrors.Namespace, "XTSE0940");

    /// <summary>It is a static error if an xsl:perform-sort has a select attribute and content other than xsl:sort and xsl:fallback. (XSLT 2.0 §13.1.1)</summary>
    public static readonly QName XTSE1040 = new QName("err", XPathErrors.Namespace, "XTSE1040");

    /// <summary>It is a static error if an xsl:key has both a use attribute and content, or neither. (XSLT 2.0 §16.3)</summary>
    public static readonly QName XTSE1205 = new QName("err", XPathErrors.Namespace, "XTSE1205");

    /// <summary>It is a static error if the method attribute of xsl:output is neither xml, html, xhtml or text nor a lexical QName with a prefix. (XSLT 2.0 §20)</summary>
    public static readonly QName XTSE1570 = new QName("err", XPathErrors.Namespace, "XTSE1570");

    /// <summary>It is a static error if a stylesheet contains two xsl:character-map declarations with the same name and the same import precedence. (XSLT 2.0 §20.1)</summary>
    public static readonly QName XTSE1580 = new QName("err", XPathErrors.Namespace, "XTSE1580");

    /// <summary>It is a static error if a name in a use-character-maps attribute is not the name of an xsl:character-map declared in the stylesheet. (XSLT 2.0 §20.1)</summary>
    public static readonly QName XTSE1590 = new QName("err", XPathErrors.Namespace, "XTSE1590");

    /// <summary>It is a static error if an xsl:character-map references itself, directly or indirectly, through use-character-maps. (XSLT 2.0 §20.1)</summary>
    public static readonly QName XTSE1600 = new QName("err", XPathErrors.Namespace, "XTSE1600");

    /// <summary>It is a static error if none of the collation URIs in a default-collation attribute is recognised. (XSLT 2.0 §3.6.1)</summary>
    public static readonly QName XTSE0125 = new QName("err", XPathErrors.Namespace, "XTSE0125");

    /// <summary>It is a static error if the input-type-annotations attribute is strip in one stylesheet module and preserve in another. (XSLT 2.0 §3.6)</summary>
    public static readonly QName XTSE0265 = new QName("err", XPathErrors.Namespace, "XTSE0265");

    /// <summary>It is a static error if the collation attribute of xsl:key is not a recognised collation URI. (XSLT 2.0 §16.3)</summary>
    public static readonly QName XTSE1210 = new QName("err", XPathErrors.Namespace, "XTSE1210");

    /// <summary>It is a static error if two xsl:key declarations with the same name have different collations. (XSLT 2.0 §16.3)</summary>
    public static readonly QName XTSE1220 = new QName("err", XPathErrors.Namespace, "XTSE1220");

    /// <summary>It is a static error if a prefix in exclude-result-prefixes is not bound to a namespace in scope. (XSLT 2.0 §11.1.3)</summary>
    public static readonly QName XTSE0808 = new QName("err", XPathErrors.Namespace, "XTSE0808");

    /// <summary>It is a static error if #default is used in exclude-result-prefixes or extension-element-prefixes when there is no default namespace in scope. (XSLT 2.0 §11.1.3)</summary>
    public static readonly QName XTSE0809 = new QName("err", XPathErrors.Namespace, "XTSE0809");

    /// <summary>It is a static error if a prefix in extension-element-prefixes is not bound to a namespace in scope. (XSLT 2.0 §18.2)</summary>
    public static readonly QName XTSE1430 = new QName("err", XPathErrors.Namespace, "XTSE1430");

    /// <summary>It is a static error if two xsl:namespace-alias declarations with the same import precedence name the same stylesheet namespace and different result namespaces. (XSLT 2.0 §11.1.4)</summary>
    public static readonly QName XTSE0810 = new QName("err", XPathErrors.Namespace, "XTSE0810");

    /// <summary>It is a static error if the stylesheet-prefix or result-prefix of an xsl:namespace-alias is not bound to a namespace in scope, or is #default with no default namespace. (XSLT 2.0 §11.1.4)</summary>
    public static readonly QName XTSE0812 = new QName("err", XPathErrors.Namespace, "XTSE0812");

    /// <summary>It is a static error if an xsl:namespace has a select attribute and content, or neither. (XSLT 2.0 §11.7)</summary>
    public static readonly QName XTSE0910 = new QName("err", XPathErrors.Namespace, "XTSE0910");

    /// <summary>It is a non-recoverable dynamic error if the value of an xsl:namespace is not a valid xs:anyURI, or is the namespace of xmlns. (XSLT 2.0 §11.7)</summary>
    public static readonly QName XTDE0905 = new QName("err", XPathErrors.Namespace, "XTDE0905");

    /// <summary>It is a non-recoverable dynamic error if the name of an xsl:namespace is neither a zero-length string nor an NCName, or is xmlns. (XSLT 2.0 §11.7)</summary>
    public static readonly QName XTDE0920 = new QName("err", XPathErrors.Namespace, "XTDE0920");

    /// <summary>It is a non-recoverable dynamic error if an xsl:namespace binds the prefix xml to a namespace other than the XML namespace, or binds that namespace to another prefix. (XSLT 2.0 §11.7)</summary>
    public static readonly QName XTDE0925 = new QName("err", XPathErrors.Namespace, "XTDE0925");

    /// <summary>It is a non-recoverable dynamic error if the value of an xsl:namespace is a zero-length string. (XSLT 2.0 §11.7)</summary>
    public static readonly QName XTDE0930 = new QName("err", XPathErrors.Namespace, "XTDE0930");

    /// <summary>It is a non-recoverable dynamic error if the content of an element has two namespace nodes with the same name and different values. (XSLT 2.0 §5.7.1)</summary>
    public static readonly QName XTDE0430 = new QName("err", XPathErrors.Namespace, "XTDE0430");

    /// <summary>It is a non-recoverable dynamic error if an element in no namespace has a namespace node for the default namespace. (XSLT 2.0 §5.7.1)</summary>
    public static readonly QName XTDE0440 = new QName("err", XPathErrors.Namespace, "XTDE0440");

    /// <summary>unparsed-entity-uri() was called with no context node, or its root is not a document node. (XSLT 2.0 §16.6.4)</summary>
    public static readonly QName XTDE1370 = new QName("err", XPathErrors.Namespace, "XTDE1370");

    /// <summary>unparsed-entity-public-id() was called with no context node, or its root is not a document node. (XSLT 2.0 §16.6.4)</summary>
    public static readonly QName XTDE1380 = new QName("err", XPathErrors.Namespace, "XTDE1380");
    /// <summary>xsl:copy was evaluated with no context item. (XSLT 2.0 §11.9.1)</summary>
    public static readonly QName XTTE0945 = new QName("err", XPathErrors.Namespace, "XTTE0945");
}
